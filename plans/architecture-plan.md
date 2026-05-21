# Architecture Plan — MaxPreps Digest Email System (Azure)

## Problem at a Glance

- **50,000 content items/day** (3× spike evenings/weekends → up to ~6,250/hr peak)
- **500,000 active favoriting users**, most following 1–5 teams
- **Bundled digest** — one email per (user, item_type) per day, max 5 items
- **30-minute SLA** from publish to delivered
- **SendGrid** is external, unreliable (multi-minute outages possible)

---

## Azure Services Selected

| Service | Role |
|---|---|
| **Azure Service Bus** (Topics + Queues) | Durable message backbone — content-published events, ready-bundle queue |
| **Azure Functions** | Stateless compute: fan-out, bundler, renderer/sender |
| **Azure Cosmos DB** | Stores content items, user favorites (hot), pending notifications, bundle state |
| **Azure Cache for Redis** | Team→user-list cache for fast fan-out; also idempotency keys |
| **Azure Blob Storage** | Output JSON payloads (mirrors the on-disk output in Part 2) |
| **Azure Monitor + App Insights** | Metrics, traces, alerting for on-call |
| **Azure Timer Trigger (Functions)** | Scheduled bundler sweep every ~5 minutes |
| **SendGrid** | External email delivery (not owned) |

---

## Data Flow (Step by Step)

```
CMS
 │
 ▼ HTTP POST / internal event
[1] Azure Service Bus Topic: content-published
 │  (message: item_id, item_type, team_id, published_at)
 │
 ▼ Service Bus Trigger
[2] Fan-Out Function
    - Fetches content item metadata → writes to Cosmos DB (content_items)
    - Looks up team followers: Redis cache → fallback to Cosmos DB (user_favorites)
    - For each follower: writes a PendingNotification record to Cosmos DB
      partition key: (user_id, item_type, date)
    - Marks the message complete
 │
 ▼ (async, separate trigger)
[3] Bundler Function  — Timer Trigger every 5 min
    - Queries Cosmos DB for PendingNotifications where:
        status = 'pending'
        AND (count ≥ 5  OR  oldest_created_at < now - 24h)
    - Groups by (user_id, item_type)
    - Selects top 5 newest items per bundle
    - Writes BundleReady record to Cosmos DB (status = 'ready')
    - Enqueues message → Service Bus Queue: ready-bundles
    - Marks PendingNotification records as 'bundled'
 │
 ▼ Service Bus Trigger
[4] Email Renderer + Sender Function
    - Reads BundleReady + content items from Cosmos DB
    - Renders subject/body per item_type (polymorphic)
    - Writes JSON payload → Azure Blob Storage (output/{user_id}_{item_type}_{ts}.json)
    - Calls SendGrid API
    - On success: marks bundle 'sent' in Cosmos DB; sets idempotency key in Redis
    - On failure: message returns to Service Bus (retry with backoff)
      After max retries → dead-letter queue
 │
 ▼
[5] Azure Monitor + App Insights
    - Custom metrics from each Function
    - Alerts on dead-letter queue depth, p95 end-to-end latency, error rate
```

---

## Scale: Handling the 3× Evening Spike

- **Service Bus** absorbs burst — no messages dropped, Fan-Out Function scales out automatically (Consumption plan)
- **Fan-Out** is the high-fan-out step: one content item → potentially thousands of PendingNotification writes.  
  Cosmos DB with RU autoscaling handles burst writes; Redis cache eliminates repeated DB reads for team→users.
- **Bottleneck most likely to appear first:** Cosmos DB write throughput during the fan-out step when a single popular team (say, 10,000 followers) publishes 10 items simultaneously. This shows up as `429 Too Many Requests` from Cosmos DB, visible as increased latency on the fan-out Function and growing Service Bus queue depth.
- **How you'd know:** Service Bus `Active Message Count` rising faster than it drains; Cosmos DB `Throttled Requests` metric spiking.
- **Mitigation:** Cosmos DB autoscale RU cap tuned to spike; batch-write PendingNotifications; shard by partition key.

---

## Failure: SendGrid Down 30 Minutes

**During outage:**
- Email Renderer Function attempts SendGrid call → fails
- Message is **not** removed from Service Bus; it is retried with exponential backoff
- Bundle state in Cosmos DB remains `ready` (not `sent`)
- Blob output JSON is already written (idempotent re-render on retry)
- Queue depth grows; no user emails are delivered

**Recovery:**
- When SendGrid comes back, Service Bus delivers queued messages
- Idempotency key in Redis (`sent:{user_id}:{item_type}:{date}`) prevents duplicate sends
- Users receive emails ~30 min late but **no duplicates, no missed emails**
- Dead-letter queue catches bundles that exhaust retries (manual investigation)

---

## Observability: 3 Dashboard Signals

1. **End-to-end latency (p95): publish_time → email_sent_time**  
   Tells us if we're meeting the 30-minute SLA. Computed from timestamps on the BundleReady record.

2. **Service Bus dead-letter queue depth (ready-bundles DLQ)**  
   Any non-zero value means users are not getting emails that should have been sent. Directly actionable — on-call investigates immediately.

3. **Fan-out Function: pending notification write failure rate**  
   If fan-out is dropping records silently (Cosmos DB throttle, transient error), users miss content in their digest with no visible symptom downstream. This is the hardest failure to notice without an explicit metric.

---

## Diagram Component List (for draw.io / Mermaid)

**Left to right flow:**

```
[CMS] → [Service Bus Topic: content-published]
       → [Azure Function: Fan-Out]
             reads ← [Redis: team→users cache]
             reads ← [Cosmos DB: user_favorites]
             writes → [Cosmos DB: pending_notifications]
             writes → [Cosmos DB: content_items]
       → [Azure Function: Bundler] (Timer, every 5 min)
             reads ← [Cosmos DB: pending_notifications]
             writes → [Cosmos DB: bundles]
             writes → [Service Bus Queue: ready-bundles]
       → [Azure Function: Email Sender]
             reads ← [Cosmos DB: bundles + content_items]
             writes → [Azure Blob Storage: output JSON]
             calls → [SendGrid]
             writes → [Redis: sent idempotency key]
             writes → [Cosmos DB: bundle status = sent]
[Azure Monitor + App Insights] ← all Functions emit custom metrics
```

---

## Next Steps (for this session)

- [ ] Produce the actual diagram (Mermaid in DESIGN.md, or draw.io export)
- [ ] Write DESIGN.md answering all 5 required prompts
- [ ] Build the C# console app (Part 2)
- [ ] Write FINDINGS.md after inspecting output
- [ ] Write AI_NOTES.md
- [ ] Write README.md
