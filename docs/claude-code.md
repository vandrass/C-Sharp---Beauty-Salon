# Working on this repo with Claude Code

The repository includes instructions and skills so that Claude Code (in the terminal, the desktop app, VS Code /
JetBrains, or a cloud session on claude.ai) works the way this project expects.

## What is in the repo
| File | What it does |
|---|---|
| `CLAUDE.md` | Loaded automatically at the start of every session: layout, commands, rules that matter |
| `.claude/skills/run-app` | Start PostgreSQL, the API and the Angular app; sign-in details; common problems |
| `.claude/skills/verify` | Run the CI quality gates locally and check UI changes in a browser at desktop + phone width |
| `.claude/skills/add-feature` | Build a backlog story as a vertical slice: domain → database → API → Angular → tests → docs |
| `.claude/skills/db-migration` | Create, review and apply EF Core migrations; safe expand/contract changes |
| `.claude/skills/sprint` | Plan a sprint, work on the branch, open/update the PR, write sprint notes and a retrospective |
| `.claude/skills/release` | Tag a version, deploy through the pipeline, check health, roll back |

## How to use them
Claude picks a skill automatically when your request matches its description. You can also call one by name:
```
/run-app
/verify
/add-feature E5-1 create an invoice from completed appointments
/sprint start sprint 4
/release v0.4.0
```
Plain requests work too. These all use the skills:
- "Run the app and show me the calendar on a phone."
- "Implement backlog story E3-4 (export/anonymize a customer)."
- "Add a `description` column to staff members."
- "We're done with this sprint: write the notes and update the PR."

## Where to run Claude Code
- **Cloud (claude.ai/code or the mobile app):** nothing to install. A new session clones the repo; the `run-app` skill
  explains how to start PostgreSQL without Docker there.
- **Your computer, terminal:** install Claude Code, `cd` into your clone and run `claude`.
  To continue a cloud session locally: `claude --teleport` (the session's branch must be pushed).
- **Visual Studio:** there is no Claude Code extension for full Visual Studio; run `claude` in its terminal
  (View → Terminal). VS Code and JetBrains Rider have official extensions.

## Good habits
- Start each sprint with `/sprint`; it reads the backlog and the last retrospective for you.
- Ask for `/verify` before any commit that touches the UI. It catches layout bugs that tests don't.
- Keep secrets out of prompts and files; see `docs/security.md`.
- When the project's conventions change, update `CLAUDE.md` or the relevant skill in the same PR, so future
  sessions follow the new rule.
