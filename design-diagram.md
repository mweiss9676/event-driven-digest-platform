# Architecture Diagram — MaxPreps Digest Email System

> Rendered with Mermaid. GitHub renders this natively; for standalone viewing use [mermaid.live](https://mermaid.live).

```mermaid
flowchart LR
    CMS([CMS]) -->|publish event| TOPIC["Service Bus Topic\ncontent-published"]
    TOPIC --> FF["Fan-Out Function\n(SB trigger)"]
    BF["Bundler Function\n(timer: 5 min)"] --> QUEUE["Service Bus Queue\nready-bundles\n(auto-retry → DLQ)"]
    QUEUE --> ES["Email Sender Function\n(SB trigger)"]
    ES -->|exhausts retries| DLQ["Dead-Letter Queue"]

    FF -->|read| RC[("Redis\nteam→users cache")]
    FF -->|fallback| UF[("Cosmos DB\nuser_favorites")]
    FF -->|write| CI[("Cosmos DB\ncontent_items")]
    FF -->|write| PN[("Cosmos DB\npending_notifications")]

    BF -->|read pending| PN
    BF -->|write bundle record| BN[("Cosmos DB\nbundles")]
    BF -->|mark bundled| PN

    ES -->|read| BN
    ES -->|read| CI
    ES -->|write payload| BLOB[("Blob Storage\noutput JSON")]
    ES -->|send| SG([SendGrid])
    ES -->|mark sent| BN
    ES -->|idempotency| IK[("Redis\nsent keys")]

    FF & BF & ES --> AM["Azure Monitor\n+ App Insights"]
```

## Component Summary

| Component | Role |
|---|---|
| CMS | Publishes content items; triggers the pipeline |
| Service Bus Topic `content-published` | Durable entry point; decouples CMS from fan-out |
| **Fan-Out Function** | Expands one team event → N user `pending_notification` rows |
| Redis `team → users` | Cache of follower lists to avoid repeated DB reads |
| Cosmos DB `user_favorites` | Source of truth for team followers (Redis fallback) |
| Cosmos DB `content_items` | Content metadata written by Fan-Out; read by Email Sender for rendering |
| Cosmos DB `pending_notifications` | One row per user per content item; Bundler reads and marks these bundled |
| **Bundler Function** | Reads pending notifications, writes durable bundle records (full ≥5 or age ≥24h) |
| Cosmos DB `bundles` | Durable email job records written by Bundler; lifecycle: ready → sent |
| Service Bus Queue `ready-bundles` | Buffers bundles for delivery; auto-retries on failure before dead-lettering |
| **Email Sender Function** | Renders and sends each bundle; marks sent on success, relies on SB retry on failure |
| Azure Blob Storage | Persists rendered JSON payload per bundle |
| SendGrid | External email delivery (not owned) |
| Redis `sent keys` | Prevents duplicate sends when Email Sender retries |
| Dead-Letter Queue | Catches bundles that exhaust all retries for manual investigation |
| Azure Monitor + App Insights | Metrics, traces, and on-call alerting across all Functions |
