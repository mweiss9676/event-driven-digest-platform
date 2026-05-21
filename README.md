# MaxPreps Digest Bundler — Take-Home Assessment

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8)

## Run the bundler

```bash
dotnet run --project src/Bundler/Bundler.csproj
```

Output JSON files and `run-report.json` are written to `output/`.

## Run the tests

```bash
dotnet test src/Bundler.Tests/Bundler.Tests.csproj
```

## Configuration

`src/Bundler/appsettings.json` controls runtime behavior:

| Key | Default | Description |
|---|---|---|
| `DataDirectory` | `data` | Path to input CSVs (relative to working directory) |
| `OutputDirectory` | `output` | Path for output JSON files (relative to working directory) |
| `ReferenceTimeUtc` | *(process start)* | Clock used for age-expiry checks; set to a fixed ISO 8601 timestamp for reproducible runs |
| `MaxBundleSize` | `5` | Maximum items per bundle |
| `AgeThresholdHours` | `24` | Hours after which a bundle is emitted regardless of size |

## Deliverables

| File | Description |
|---|---|
| `DESIGN.md` | Part 1: Azure architecture design |
| `design-diagram.md` | Part 1: Architecture diagram (Mermaid) |
| `FINDINGS.md` | Part 2: Data anomalies, spec decisions, edge cases |
| `AI_NOTES.md` | Part 3: AI workflow notes |
| `src/` | Part 2: C# console app source |
| `data/` | Input CSVs |
| `output/` | Runtime output (created on first run) |
