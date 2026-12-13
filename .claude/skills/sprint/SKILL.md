---
name: sprint
description: Run the team process for this project: plan a sprint from the backlog, work in small commits on the sprint branch, open/update the pull request, write sprint notes with a review and retrospective. Use when starting or finishing a sprint, or when asked to "move to the next phase".
---

# Sprint workflow

## Plan
1. Read `docs/backlog.md`, the last `docs/sprints/sprint-N.md` (carried-over items, retro actions) and open PRs,
   including Dependabot's: plan a dependency-update story when any are waiting (LTS policy in `.github/dependabot.yml`).
2. Pick a sprint goal (one sentence) and the stories that serve it; pull in carried-over items first.
3. Make sure `master` is current: the previous sprint's PR is merged (ask the user; never merge without their explicit
   request) and the work branch starts from the latest `master`:
   ```bash
   git fetch origin master && git switch -C <branch> origin/master
   ```
4. Briefly tell the user the goal, the stories and anything risky before writing code.

## Build
- One story at a time with the `add-feature` skill; backend and frontend can be separate commits.
- Conventional Commits; push regularly so CI runs.
- Keep the sprint PR focused: if it grows past ~2,000 changed lines (excluding generated code), split it.

## Open / update the pull request
- Use `.github/pull_request_template.md` (What & why, How to test, Screenshots, Checklist), base `master`.
- With the GitHub REST API (`gh api`), e.g.
  `gh api repos/{owner}/{repo}/pulls -f title=... -f head=<branch> -f base=master -f body=@body.md`.
- Watch CI (`gh api repos/{owner}/{repo}/commits/<sha>/check-runs`); fix root causes, never skip tests.

## Close the sprint
- `docs/sprints/sprint-N.md`: goal, done table, not done/moved (and why), demo steps, retrospective (went well /
  to improve, concrete actions).
- Update `docs/backlog.md` (✅ and "→ Sprint N+1"), `README.md` status, ADRs for design decisions.
- After the user merges: suggest a release tag (`release` skill).
