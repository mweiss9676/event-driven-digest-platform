# FINDINGS.md — Part 2 Data Anomalies & Decisions

## Data Anomalies

### Malformed rows (5 total across 3 CSVs)

| File | Line | Problem |
|---|---|---|
| `pending_notifications.csv` | 10002 | `created_at_utc` = `"not-a-date"` — literal string, not a timestamp |
| `content_items.csv` | 5002 | `item_id` = `"not-a-uuid"` — not a valid GUID |
| `content_items.csv` | 5004 | `published_at_utc` = `"yesterday"` — relative string, not ISO 8601 |
| `user_favorites.csv` | 3002 | `user_id` is empty — blank leading field |
| `user_favorites.csv` | 3003 | `team_id` = `"garbage"` — not a valid GUID |

All five are silently skipped with a logged reason; the job does not crash.

### Orphan content items (2 skips)

Two parsed notifications reference `item_id` values that do not exist in `content_items.csv`:
- `79f481d4-452f-49ae-8147-139bb3981ccb` (notification also has an empty `item_type` field)
- `54270a0f-c71a-43f9-b758-ca2625049975`

A third notification (`125c9b11-5782-4b17-a6c6-5aa24f676bef`) also points to a missing content item, but that row is already excluded at parse time due to the bad date — so it never reaches the matcher.

### Favorites coverage is suspiciously sparse

The `user_favorites.csv` contains 3,002 rows covering only **75 unique users** and implying ~40 team favorites per user on average. Meanwhile, `pending_notifications.csv` has **1,085 distinct users**, of whom **1,012 (93%) have zero entries in favorites**. This drives the 1,483 `no_favorite` skips (85% of all valid parsed notifications).

That ratio looks like a data export problem rather than a business truth — in production you'd want to confirm whether the favorites snapshot is complete before treating 93% of users as ineligible.

### All notifications are >9 days old

Valid `created_at_utc` values range from 2026-05-09 to 2026-05-12. With a reference time of 2026-05-21 (process start), every bundle exceeds the 24-hour age threshold. This means **0 bundles are pending**: every group either hit the 5-item cap (486 full bundles) or fired on age expiry (272 age-expired bundles).

In a live run the pending count would be non-zero; the 0 here is a dataset artifact, not a code bug.

---

## Spec Ambiguities & Decisions

### 1. "Older than 24 hours" — relative to what?

The spec says the bundle is ready when "the oldest item in it is >24h old" but doesn't define the reference clock. I used the **process start time** (`DateTimeOffset.UtcNow` captured once at startup) stored in `appsettings.json` as `ReferenceTimeUtc` (overridable for testing). This keeps the entire run deterministic and avoids clock-skew between rows processed early vs. late.

### 2. "Newer items are preferred" — which timestamp?

The spec says prefer newer items when trimming to 5, but two timestamps exist: notification `created_at_utc` and content `published_at_utc`. I used **content `published_at_utc`** because it reflects the editorial recency of the item itself, not the pipeline processing time. A content item published yesterday is more recent than one published last week regardless of when the notification was queued.

### 3. "Per day" bundling — what defines a day?

The spec says "at most one digest per content type per day, per user." I interpreted this as a **`DateOnly` bucket on the notification's `created_at_utc` (UTC date)**. So the grouping key is `(user_id, item_type, DateOnly)`. Two notifications for the same user and item type on different UTC dates produce separate bundles.

### 4. "Oldest item" for the age check — notification or content?

The spec says "oldest item in [the bundle] is >24h old." I used **notification `created_at_utc`** for this check because the age threshold is about how long the notification has been waiting, not how old the content is. The content could be days old before the notification is even generated.

### 5. Output filename timestamp

The spec says `{user_id}_{item_type}_{timestamp}.json`. I used **`DateTimeOffset.UtcNow` at each file write** (formatted as `yyyyMMddTHHmmssZ`). In practice all writes complete within the same second so filenames are effectively stable within a run, but two runs started at the same second could collide — a `run_id` prefix would fully prevent that.

---

## Edge Cases in Output

- **0 pending bundles**: expected given data age (see above). In production this would be non-zero.
- **Single-item bundles**: some age-expired bundles contain only 1 item. This is correct — a user with one notification older than 24h gets a bundle of one.
- **Item type distribution**: Photogallery is the most common notification type (2,630), Article the least common (2,351). The output bundle counts will roughly reflect this ratio.
- **Content items older than notifications**: `content_items.csv` has entries as far back as 2026-04-11, more than a month before the earliest notification. Those items appear in bundles only when a notification references them — the content age itself doesn't gate inclusion.

---

## What I'd Do With More Time

1. **Validate the favorites data** — confirm whether the 93% no-favorite rate is a real data problem or a truncated export. The answer changes the skip-rate interpretation significantly.
2. **Idempotency on the output filenames** — right now two runs with the same reference time produce colliding filenames. A `run_id` prefix (or appending it to the filename) would prevent overwriting previous output.
3. **Streaming CSV reads** — `File.ReadAllLinesAsync` loads each CSV fully into memory. For production-scale files (millions of rows) a streaming reader with `IAsyncEnumerable<T>` would reduce peak RSS substantially.
4. **Structured logging** — `Console.WriteLine` for skip reasons is fine for a CLI demo but in production each skip should be a structured log event (with `notification_id`, `reason`, and relevant IDs) so you can query the skip log directly in your observability tool.
