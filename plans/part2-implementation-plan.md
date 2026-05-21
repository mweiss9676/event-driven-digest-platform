# Part 2 — C# Implementation Plan

## Decisions Log

| # | Decision | Rationale |
|---|---|---|
| 1 | `ReferenceTimeUtc` in `appsettings.json`, falls back to `DateTime.UtcNow` | Makes "now" configurable without code changes; `IClock` interface keeps tests deterministic |
| 2 | "Newer items" when trimming = `content.published_at_utc` | Content freshness is the user-facing concept; `created_at_utc` on notifications is an internal fan-out artifact |
| 3 | Filename timestamp = `DateTime.UtcNow` at write time; bundle record carries `run_id` (GUID, shared per run) + `bundle_id` (GUID, unique per bundle) | `run_id` links all output files and the run report to a single execution; `bundle_id` is the idempotency key a downstream sender would use |
| 4 | Grouping key = `(user_id, item_type, date(notification.created_at_utc))` | Day-bucketing enforces "at most one digest per content type per day"; merging across days silently drops older content when trimming to 5 |
| 5 | `Bundler.sln` solution file at repo root of `src/` | Single `dotnet test` from `src/` runs everything |

---

## Project Structure

```
src/
├── Bundler.sln
├── Bundler/
│   ├── Bundler.csproj
│   ├── Program.cs
│   ├── appsettings.json
│   ├── Configuration/
│   │   └── AppSettings.cs
│   ├── Clock/
│   │   ├── IClock.cs
│   │   └── SystemClock.cs
│   ├── Models/
│   │   ├── PendingNotification.cs
│   │   ├── UserFavorite.cs
│   │   ├── ContentItem.cs
│   │   ├── BundleKey.cs
│   │   ├── ValidatedNotification.cs
│   │   └── EmailPayload.cs
│   ├── Parsing/
│   │   └── CsvParser.cs
│   ├── Matching/
│   │   └── NotificationMatcher.cs
│   ├── Bundling/
│   │   └── BundleBuilder.cs
│   ├── Rendering/
│   │   ├── EmailRendererBase.cs
│   │   ├── ArticleRenderer.cs
│   │   ├── PhotogalleryRenderer.cs
│   │   ├── VideoRenderer.cs
│   │   ├── RankingRenderer.cs
│   │   └── RendererFactory.cs
│   ├── Output/
│   │   └── OutputWriter.cs
│   └── Reporting/
│       ├── RunReport.cs
│       └── SkipReason.cs
└── Bundler.Tests/
    ├── Bundler.Tests.csproj
    ├── BundleBuilderTests.cs
    └── CsvParserTests.cs
```

---

## Phase 1 — Scaffold

1. `dotnet new sln -n Bundler -o src`
2. `dotnet new console -n Bundler -o src/Bundler --framework net8.0`
3. `dotnet new xunit -n Bundler.Tests -o src/Bundler.Tests --framework net8.0`
4. `dotnet sln src/Bundler.sln add src/Bundler/Bundler.csproj src/Bundler.Tests/Bundler.Tests.csproj`
5. `dotnet add src/Bundler.Tests/Bundler.Tests.csproj reference src/Bundler/Bundler.csproj`
6. Set in both `.csproj` files:
   - `<Nullable>enable</Nullable>`
   - `<ImplicitUsings>enable</ImplicitUsings>`
7. Add `Microsoft.Extensions.Configuration.Json` to `Bundler.csproj` for `appsettings.json` support
8. Add `appsettings.json` with `CopyToOutputDirectory = Always`

### `appsettings.json`
```json
{
  "ReferenceTimeUtc": null
}
```

---

## Phase 2 — Models

All are `record` types with nullable reference types enabled.

### `PendingNotification`
```
notification_id (Guid), user_id (Guid), item_type (string),
item_id (Guid), team_id (Guid), created_at_utc (DateTimeOffset)
```

### `UserFavorite`
```
user_id (Guid), team_id (Guid), favorited_at_utc (DateTimeOffset)
```

### `ContentItem`
```
item_id (Guid), item_type (string), team_id (Guid),
title (string), published_at_utc (DateTimeOffset), url (string)
```

### `BundleKey`
```
user_id (Guid), item_type (string), date (DateOnly)
```
`DateOnly` derived from `notification.created_at_utc.Date`.

### `ValidatedNotification`
Notification + joined ContentItem — the unit that enters the bundler after matching.

### `EmailPayload`
```
bundle_id (Guid), run_id (Guid), user_id (Guid),
item_type (string), date (DateOnly),
subject (string), items (list of rendered item lines),
ready_reason (string: "Full" | "AgeExpired"),
generated_at_utc (DateTimeOffset)
```

---

## Phase 3 — CSV Parsing

`CsvParser` — static class, one async method per file.

- Parse header row; derive column indices by name (not position) — tolerates extra columns
- Wrap each row parse in try/catch; on failure record a `SkipReason.Malformed` and continue
- Validate Guid fields, DateTimeOffset fields; any parse failure = malformed skip
- Return `(IReadOnlyList<T> rows, IReadOnlyList<ParseError> errors)`
- All three files read in parallel via `Task.WhenAll`

---

## Phase 4 — Matching & Validation

`NotificationMatcher` — takes the three parsed lists, returns validated notifications + skip log.

**Steps:**
1. Build `HashSet<(Guid userId, Guid teamId)>` from user favorites — O(1) lookup
2. Build `Dictionary<Guid, ContentItem>` keyed by `item_id`
3. For each notification:
   - Look up content item by `item_id` → missing = `SkipReason.OrphanContentItem`
   - Check `(user_id, team_id)` in favorites set → missing = `SkipReason.NoFavorite`
   - Emit `ValidatedNotification` on success

---

## Phase 5 — Bundling

`BundleBuilder` — takes validated notifications + `IClock`, returns ready bundles + pending bundles.

**Steps:**
1. Group by `BundleKey` = `(user_id, item_type, DateOnly(created_at_utc))`
2. For each group, sort by `content.published_at_utc` descending, take top 5 (recency preference)
3. Evaluate ready conditions on the trimmed set:
   - **Full**: count == 5
   - **AgeExpired**: `clock.UtcNow - oldest_notification.created_at_utc > 24h`
   - **Pending**: neither — keep in report but don't emit
4. Emit `ReadyBundle` for Full and AgeExpired groups

**Note on trimming order of operations:** sort by `published_at_utc` desc, take 5, THEN check age on the oldest `created_at_utc` in the trimmed set.

---

## Phase 6 — Rendering (Class Hierarchy)

```
EmailRendererBase (abstract)
├── ArticleRenderer
├── PhotogalleryRenderer
├── VideoRenderer
└── RankingRenderer
```

`EmailRendererBase` defines:
- `abstract string RenderSubject(IReadOnlyList<ValidatedNotification> items)`
- `abstract string RenderItemLine(ValidatedNotification item)`
- `EmailPayload Render(ReadyBundle bundle, Guid runId)` — calls the two abstract methods, builds payload

`RendererFactory` — maps `item_type` string to concrete renderer instance at startup (dictionary, not switch). Throws on unknown type so we catch data anomalies early.

### Subject line examples
| Type | Format |
|---|---|
| Article | `"5 new articles for your teams"` |
| Photogallery | `"3 new photo galleries for your teams"` |
| Video | `"2 new videos for your teams"` |
| Ranking | `"Week's rankings are in — 4 updates for your teams"` |

---

## Phase 7 — Output

`OutputWriter` — async, one method to write a bundle JSON, one for the run report.

- Bundle files: `output/{user_id}_{item_type}_{yyyyMMddTHHmmssZ}.json`
  - Timestamp = `DateTime.UtcNow` at moment of write
- Run report: `output/run-report.json`
- Stdout summary printed after all files written

### Run report fields
```
run_id, started_at_utc, duration_ms,
notifications_read, notifications_parsed, notifications_skipped,
skips_by_reason: { malformed, no_favorite, orphan_content_item },
bundles_ready: { full, age_expired },
bundles_pending,
files_written
```

---

## Phase 8 — Unit Tests

### `BundleBuilderTests`
- `Bundle_IsReady_WhenFull` — exactly 5 items → Full
- `Bundle_IsReady_WhenAgeExpired` — 3 items, oldest > 24h → AgeExpired
- `Bundle_IsPending_WhenNeitherConditionMet` — 3 items, all recent
- `Bundle_TrimsToNewest_WhenOver5` — 6 items → keeps 5 by `published_at_utc` desc
- `Bundle_GroupsByDay` — notifications on two different dates produce two separate bundles

### `CsvParserTests`
- `ParseNotification_SkipsMalformedRow` — invalid GUID in a field → skip, error recorded
- `ParseNotification_ReadsValidRow` — golden path

---

## Program Flow (`Program.cs`)

```
1. Load appsettings → resolve ReferenceTimeUtc → build IClock
2. Generate run_id (Guid.NewGuid())
3. Task.WhenAll: parse all three CSVs
4. Match & validate notifications
5. Build bundles
6. Render ready bundles
7. Write output files (await each)
8. Write run-report.json
9. Print stdout summary
```

---

## Open Items / FINDINGS candidates

- All data is from May 11–12; with `DateTime.UtcNow` as reference, everything is age-expired — document in FINDINGS.md
- Verify whether `item_type` on a notification ever mismatches the corresponding content item's `item_type` — likely a seeded anomaly
- Check for duplicate `notification_id` values — spec doesn't say they're unique
- Check for users with notifications but no favorites rows at all vs. users with favorites for a different team
