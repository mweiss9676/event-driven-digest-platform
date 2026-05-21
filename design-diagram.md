# Architecture Diagram — MaxPreps Digest Email System

> Rendered with Mermaid. GitHub renders this natively; for standalone viewing use [mermaid.live](https://mermaid.live).

```mermaid
flowchart LR
    CMS([CMS]) -->|publish event| TOPIC["Service Bus Topic\ncontent-published"]
    TOPIC --> FF["Fan-Out Function\n(SB trigger)"]
    BF["Bundler Function\n(timer: 5 min)"] --> QUEUE["Service Bus Queue\nready-bundles"]
    QUEUE --> ES["Email Sender Function\n(SB trigger)"]
    ES --> SG([SendGrid])
    ES -->|max retries| DLQ["Dead-Letter Queue"]

    FF -->|read| RC[("Redis\nteam→users cache")]
    FF -->|fallback| UF[("Cosmos DB\nuser_favorites")]
    FF -->|write| PN[("Cosmos DB\npending_notifications")]
    BF -->|read/write| PN
    ES -->|read/write| CDB[("Cosmos DB\nbundles + content_items")]
    ES -->|write payload| BLOB[("Blob Storage\noutput JSON")]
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
| Cosmos DB `pending_notifications` | One row per user per content item; bundler input |
| **Bundler Function** | Groups pending rows into ready bundles (full ≥5 or age ≥24h) |
| Cosmos DB `bundles + content_items` | Bundle state and content metadata read by Email Sender |
| Service Bus Queue `ready-bundles` | Buffers bundles awaiting SendGrid delivery; provides retry + DLQ |
| **Email Sender Function** | Renders and sends each bundle; handles SendGrid failures via SB retry |
| Azure Blob Storage | Persists rendered JSON payload per bundle |
| SendGrid | External email delivery (not owned) |
| Redis `sent keys` | Prevents duplicate sends when Email Sender retries |
| Dead-Letter Queue | Catches bundles that exhaust all retries for manual investigation |
| Azure Monitor + App Insights | Metrics, traces, and on-call alerting across all Functions |
```
