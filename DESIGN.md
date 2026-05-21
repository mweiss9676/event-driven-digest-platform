# DESIGN.md — MaxPreps Digest Email System (Azure)

## 1. Components & Services

| Service | Role |
|---|---|
| **Azure Service Bus — Topic (`content-published`)** | Decouples the CMS publish event from the fan-out step. Durable, guaranteed delivery; if Fan-Out is slow or down, events queue up without loss. |
| **Azure Service Bus — Queue (`ready-bundles`)** | Buffers bundles awaiting delivery to SendGrid. Built-in retry and dead-lettering means the Email Sender never needs custom retry logic. |
| **Azure Functions — Fan-Out** | Triggered by the Service Bus topic. Expands one team event into one `pending_notification` row per follower. Scales out horizontally under burst. |
| **Azure Functions — Bundler** | Timer-triggered every 5 minutes. Sweeps Cosmos DB for notification groups that have crossed the "ready" threshold and enqueues them for sending. |
| **Azure Functions — Email Sender** | Triggered by the ready-bundles queue. Renders and sends each bundle; handles SendGrid failures via Service Bus retry semantics. |
| **Azure Cosmos DB** | Stores content items, user favorites, pending notifications, and bundle state. Partition key on `(user_id, item_type)` supports efficient point reads and writes. Autoscale RU handles burst fan-out writes. |
| **Azure Cache for Redis** | Two roles: team-to-follower-list cache (eliminates repeated DB lookups during fan-out) and sent idempotency keys (`sent:{user_id}:{item_type}:{date}`) to prevent duplicate emails on retry. |
| **Azure Blob Storage** | Persists rendered email JSON payloads — one file per bundle, matching the on-disk output format. |
| **Azure Monitor + App Insights** | Custom metrics and distributed traces emitted by each Function; alerting for on-call. |
| **SendGrid** | External email delivery. Treated as an unreliable downstream dependency — not owned, not controlled. |

---

## 2. Data Flow

**Step 1 — Publish**
CMS publishes a content item → drops a message on Service Bus Topic `content-published`:
`{ item_id, item_type, team_id, published_at }`

**Step 2 — Fan-Out** *(Service Bus trigger)*
- Writes content item metadata to Cosmos DB (`content_items`)
- Looks up followers of `team_id` from Redis cache; falls back to Cosmos DB (`user_favorites`) on cache miss
- For each follower: writes a `pending_notification` row to Cosmos DB
  `{ user_id, item_type, item_id, status: "pending", created_at }`
- Acknowledges the Service Bus message

**Step 3 — Bundler** *(timer trigger, every 5 minutes)*
- Queries Cosmos DB for `pending_notifications` grouped by `(user_id, item_type)` where:
  - `count >= 5` (bundle is full), **or**
  - `oldest created_at < now − 24h` (age-expired)
- Selects the 5 newest items per group
- Writes a `bundle` record to Cosmos DB (`status: "ready"`)
- Enqueues a message to Service Bus Queue `ready-bundles`
- Marks source rows `status: "bundled"`

**Step 4 — Email Sender** *(Service Bus trigger)*
- Reads bundle and content items from Cosmos DB
- Renders subject and body using per-item-type rendering logic (polymorphic — no switch on string)
- Writes JSON payload to Blob Storage: `output/{user_id}_{item_type}_{timestamp}.json`
- Calls SendGrid API
  - **Success:** marks bundle `sent` in Cosmos DB; writes idempotency key to Redis
  - **Failure:** message is not acknowledged → Service Bus retries with exponential backoff; after max retries → dead-letter queue

---

## 3. Scale

Each stage is independently scalable and decoupled by queues, so the 3× evening spike is absorbed without cascading pressure.

**Where load lands:**
Service Bus absorbs the burst immediately — no events are dropped regardless of downstream throughput. Fan-Out Functions scale out horizontally (Consumption plan); multiple instances drain the topic in parallel.

**Bottleneck most likely to appear first: Cosmos DB write throughput during fan-out.**
A popular team with 10,000 followers publishing 5 items in a short window generates 50,000 `pending_notification` writes in seconds. This surfaces as `429 TooManyRequests` from Cosmos DB, which shows up as:
- Service Bus `Active Message Count` on `content-published` rising faster than it drains
- Cosmos DB `Throttled Requests` metric spiking
- Fan-Out Function average duration increasing (backing off and retrying)

**Mitigation:** Cosmos DB autoscale RU cap tuned to the spike write rate; `pending_notification` writes batched per Function invocation; partition key distributes writes evenly across logical partitions.

---

## 4. Failure: SendGrid Down 30 Minutes

**During the outage:**
- Email Sender calls SendGrid → fails
- Message is **not** removed from Service Bus — retried with exponential backoff
- Bundle status remains `ready` in Cosmos DB (never transitions to `sent`)
- Blob output JSON is already written; re-rendering on retry is idempotent
- `ready-bundles` queue depth grows; no emails are delivered

**Recovery:**
- When SendGrid recovers, queued messages are delivered and the Email Sender resumes normally
- The Redis idempotency key (`sent:{user_id}:{item_type}:{date}`) prevents a duplicate send if a message was partially processed before the outage
- Users receive emails late but **no duplicates, no missed emails**
- Any bundle that exhausts all retries lands in the dead-letter queue for manual investigation

---

## 5. Observability

**Signal 1 — End-to-end latency p95: `published_at` → `sent_at`**
The primary SLA signal. If p95 exceeds 30 minutes, something in the pipeline is backed up. Computed from timestamps on the bundle record. Catches slow fan-out, a stalled bundler sweep, and SendGrid latency simultaneously.

**Signal 2 — `ready-bundles` dead-letter queue depth**
Any non-zero value means users are not receiving emails they should have gotten. Directly actionable — on-call investigates immediately. Zero is the only acceptable steady state.

**Signal 3 — Fan-Out pending notification write failure rate**
The hardest failure mode to detect without an explicit metric: if Fan-Out silently drops `pending_notification` rows due to Cosmos DB throttling or a transient error, users miss content from their digest with no visible downstream symptom. End-to-end latency won't catch it (no bundle is ever created). DLQ depth won't catch it (nothing makes it to the queue). Only an explicit write failure counter on the Fan-Out step surfaces it.
