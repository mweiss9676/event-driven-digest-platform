# AI_NOTES.md — Part 3: AI Workflow

## 1. What I Used

- **Claude Code (claude-sonnet-4-6)** via the desktop app, the primary tool for the entire assessment. Used for architecture design, C# implementation, test writing, and data inspection.
- **Multi-session workflow** across several conversations, with `.claude/progress/master/progress.md` carrying context between sessions and a planning document (`part2-implementation-plan.md`) written before any code to resolve design decisions upfront.
- **PowerShell one-liners** executed by Claude Code for data inspection (finding malformed rows, date ranges, user/team counts) without leaving the Claude Code session.

No IDE Copilot, no ChatGPT, no external MCP servers.

## 2. One Prompt That Worked Well

> "Before we write any code for Part 2, let's design the full implementation in a plan document. Walk through each phase from CSV parsing through output writing. For each phase, call out the key decisions I'll need to make - clock source, recency definition, bundling key, output filename format - and document the option I pick with a one-line rationale. Also list FINDINGS.md candidates as you go."

**Why it worked:** Forcing an explicit decision log before any code was written meant ambiguities got resolved once (in writing) rather than repeatedly as each file was implemented. The "FINDINGS candidates as you go" rider also meant anomalies were captured in the moment rather than reconstructed at the end. The resulting `.claude/plans/part2-implementation-plan.md` served as the single source of truth throughout all implementation sessions.

## 3. One Thing AI Got Wrong

During Phase 7 output writing, the initial `Program.cs` used a relative path like `../../../../../../data/` computed from the binary output directory (`bin/Debug/net8.0/`) rather than from the working directory. The code ran fine when invoked as `dotnet run` from the `src/Bundler/` folder, but broke when run from the repo root or launched directly from Visual Studio (which sets the working directory to `bin\Debug\net8.0\`).

The fix had two parts: (1) `DataDirectory` and `OutputDirectory` were moved to `appsettings.json` and resolved with `Path.GetFullPath(setting, Directory.GetCurrentDirectory())` so paths are always relative to wherever the user invokes the command; (2) the `data/` CSVs were added as `<Content>` items in the csproj with `CopyToOutputDirectory=PreserveNewest` so the binary directory always has a local copy regardless of where the process is launched from.

## 4. What I Did That AI Didn't

- **Decided on the bundling "day" definition.** The spec says "per day, per user" but is silent on what constitutes a day boundary. AI would have picked something reasonable, but I made the explicit call to use `DateOnly` on notification `created_at_utc` (UTC) and documented it so a reviewer knows the rule isn't arbitrary.
- **Kept configuration decoupled from domain logic.** When moving `MaxBundleSize` and `AgeThresholdHours` to `appsettings.json`, AI suggested passing the `AppSettings` object directly into `BundleBuilder`. I overruled this and had it pass the resolved scalar values instead, keeping the bundling logic independent of the configuration shape. Small call, but the kind that matters in a real codebase.
- **All multi-session continuity.** AI has no memory across sessions. I maintained session notes in `.claude/progress/master/progress.md` to carry context forward each time. The session discipline was mine.

## 5. Agentic Workflow

Yes, two distinct agentic patterns:

**Plan-then-implement:** Before writing any Part 2 code, a planning document was drafted covering all 8 implementation phases, design decisions, project structure, and FINDINGS candidates. Only after reviewing and editing that plan did implementation begin. This split prevented mid-implementation backtracking on decisions like clock source, recency definition, and output filename format.

**Parallel CSV parsing (in the code):** `Task.WhenAll` on the three `ParseXxxAsync` calls mirrors the agentic "fan-out then join" pattern at the code level; all three files are read concurrently, and the pipeline blocks only for the slowest one.

**What I'd add with more time:** A post-run diagnostic agent using the Claude API that takes `run-report.json` as input and returns a plain-English anomaly report: flags skip rates above a threshold, calls out item types that are over- or under-represented in the output bundles, and surfaces anything that looks like a data coverage problem rather than normal business variance. It is a single structured API call, the input is already on disk, and it slots naturally into the pipeline as a final step after the bundler exits.