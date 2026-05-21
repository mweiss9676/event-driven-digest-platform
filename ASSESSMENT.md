# Senior Backend Engineer — Take-Home Assessment

**Time budget:** 1–2 hours total. Spend your time however you want across the three parts.
**AI use:** Expected and evaluated. Use whatever tools you'd use on the job (Claude Code, Cursor, Copilot, ChatGPT, agents, sub-agents, MCP servers — anything).
**Deliverable:** A single ZIP or a public Git repo link containing everything described in the *Submission* section below.

---

## The Problem

MaxPreps publishes thousands of new content items every day — articles, photo galleries, videos, and weekly rankings — covering high school sports teams across the country. Millions of users follow specific teams, and each day we send them a single **bundled digest email** of new content relevant to the teams they follow.

You're being asked to (1) design the distributed system that does this end-to-end and (2) implement a narrow, real slice of it in C#.

### Real-world scale (use these numbers in your design)
- ~50,000 new content items published per day, peaking ~3× during evenings / weekends
- ~5,000,000 total users; ~500,000 active "favoriters" with at least one team followed
- Most users follow 1–5 teams; some follow 20+
- Users get a **bundled digest** — one email containing multiple new items for their teams, not one email per new item. At most one digest per content type per day, per user.
- Target: from "content published" to "digest delivered" within ~30 minutes
- Email is sent through an external provider (assume **SendGrid**) — *you do not own that service and it occasionally has multi-minute outages*

---

## Part 1 — System Design

Design the full system as a distributed architecture on **AWS, Azure, or GCP** (pick one; AWS is what we use). This is a paper exercise — no code.

### Deliverables
1. **One architecture diagram** (draw.io, Excalidraw, Lucidchart, Mermaid, even a clear photo of a whiteboard — we don't care about the tool, only that it's legible).
2. **A 1–2 page written explanation** (`DESIGN.md`) answering all of the following prompts directly. Use headings — don't bury the answers.

### Required prompts to answer in `DESIGN.md`
1. **Components & services.** List every cloud service / component in your diagram and one sentence each on why it's there.
2. **Data flow.** Walk through what happens from the moment a new article is published in the CMS to the moment a user receives the email containing it.
3. **Scale.** How does the system handle a 3× evening spike? Where is the bottleneck most likely to appear first, and how would you know?
4. **Failure.** SendGrid is down for 30 minutes. What happens to your system during the outage? What does recovery look like — do users get duplicate emails, missed emails, or neither?
5. **Observability.** What three metrics or signals would you put on a dashboard for the on-call engineer, and why those three?

### Constraints (read these — they're the boundaries)
- You may use any managed services (queues, streams, serverless, databases, caches, etc.).
- You may **not** hand-wave by saying "we'll use a microservice for that" — name the actual service (e.g., "Lambda triggered by SQS" not "a worker").
- Don't design for hypothetical future requirements. Solve the problem stated above.

---

## Part 2 — C# Implementation

Implement one slice of the system you designed: **the bundler/renderer.** Given raw pending-notification events and user-favorite data, produce ready-to-send email digest payloads on disk.

### What you're given (in `/data/`)
- `pending_notifications.csv` — `(notification_id, user_id, item_type, item_id, team_id, created_at_utc)`
- `user_favorites.csv` — `(user_id, team_id, favorited_at_utc)`
- `content_items.csv` — `(item_id, item_type, team_id, title, published_at_utc, url)`
- `item_type` is one of: `Article`, `Photogallery`, `Video`, `Ranking`

### What to build
A .NET 8+ console app (or service) that:
1. **Reads** all three CSVs asynchronously.
2. **Joins** pending notifications to content items and validates the user actually favorites the team.
3. **Bundles** per `(user_id, item_type)` with these rules:
   - Max **5 items** per bundle.
   - Bundle becomes "ready" when full **or** when oldest item in it is >24h old (use `created_at_utc` of the notification).
   - Newer items are preferred when a bundle would exceed 5.
4. **Renders** each ready bundle into an `EmailPayload` using a class hierarchy where **each item type has its own rendering logic** (subject line + body line format). Example: an Article bundle subject should read differently from a Ranking bundle subject. The hierarchy and polymorphism are the point — don't switch on a string.
5. **Writes** each ready bundle as a JSON file to `/output/{user_id}_{item_type}_{timestamp}.json`.
6. **Emits a run report** at the end: write `output/run-report.json` *and* print a human-readable summary to stdout. Include at minimum: notifications read, parsed, skipped (with reasons broken out — malformed, no favorite, orphan content item), bundles ready by reason (full vs. age-expired), files written, wall-clock duration. These should be the same signals you'd put on an on-call dashboard in your Part 1 design.

### Hard requirements
- Use `async`/`await` for all I/O.
- Use a class hierarchy (abstract base or interface + concrete per-type classes) for rendering — no `switch` on item type.
- Parallelize where it makes sense (you choose where).
- **Unit tests** that cover the bundling rules (full vs. age-expired vs. pending) and at least one parsing / error-handling path. Tests should be runnable via a single command. We're not asking for 100% coverage in the time budget — show us that you treat tests as part of "done".
- Include a README with one command to run the program and one command to run the tests.

### Things we will look for in code review (not a checklist — signals)
- Idiomatic C#: LINQ, records where appropriate, nullable reference types, sensible namespaces.
- Sensible separation of concerns. We don't need DDD-grade architecture for this — but we should be able to see where parsing ends, where matching/bundling lives, and where rendering happens.
- Reasonable handling of malformed rows (skip + log, don't crash the job).

### Findings to report

Before you submit, **look at your output.** Look at the data. Notice things. Write them down in `FINDINGS.md`.

We deliberately seeded the input data with some anomalies, and the spec itself contains some genuine ambiguities. You'll only catch them by actually reading the data and inspecting your output — not by asking AI to generate the code and submitting. This deliverable is where you show us your judgement.

Cover, at minimum:
- **Data anomalies** in the input — what's weird, what's broken, what surprised you
- **Spec ambiguities** you ran into, and the calls you made (don't email us to ask — decide and document)
- **Edge cases in your output** worth flagging — samples, surprises, things that look wrong
- **Assumptions** anywhere a teammate would ask *"why this and not that?"*
- **What you'd do with another hour or another day** — real concerns, not nice-to-haves

A single page is plenty. We grade what you noticed and how you reasoned about it, not bullet count.

### Things we will not penalize
- No production-grade infrastructure — no DI container, no logging framework (`Console.WriteLine` is fine), no retry / config system.
- Not finishing every "ready" bundle if you ran out of time — partial is fine if the code that exists is clear.

---

## Part 3 — AI Workflow Notes

Write a short `AI_NOTES.md` answering:

1. **What did you use?** Models, tools, agents, IDE integrations, MCP servers, custom prompts — whatever you reached for.
2. **One prompt that worked well.** Paste it, and a short note on why it worked.
3. **One thing AI got wrong** and how you caught it and fixed it.
4. **What you did that AI didn't.** Decisions, judgement calls, corrections.
5. **Agentic workflow (if any).** Did you use multi-step / autonomous / sub-agent workflows, or run things in parallel? If yes, describe. If no, describe how you *would* if you had more time.

> If you did not use AI at all, write that here and explain what your workflow would have been with AI. We won't auto-reject you, but the role expects hands-on agentic-AI development, so be ready to talk about it in the next round.

---

## Submission

A single ZIP or Git repo link containing:

```
/
├── DESIGN.md
├── design-diagram.{png|jpg|svg|drawio|excalidraw}
├── FINDINGS.md
├── AI_NOTES.md
├── README.md                      ← how to run your code + tests
├── src/                           ← your C# project
├── data/                          ← the CSVs we provided (so the project runs as-is)
└── output/                        ← can be empty; created at runtime
```

Email the link or zip to **<recruiter-email>** with subject `Take-home — <Your Name>`.
