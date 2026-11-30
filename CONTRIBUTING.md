# How we work

This project simulates a small product team. The process is deliberately lightweight but complete.

## Planning
- **Backlog**: GitHub Issues, one issue per user story or bug (use the templates). Epics are labels (`epic: scheduling`).
- **Board**: GitHub Projects with columns *Backlog → Ready → In progress → In review → Done*.
- **Sprints**: 1–2 weeks. Each sprint has a goal, a planning note, a short demo on staging and a retrospective
  (keep notes in `docs/sprints/`).
- **Definition of Ready**: story has acceptance criteria and an estimate, and its dependencies are done.
- **Definition of Done**: merged to `master`, CI green, tests cover the acceptance criteria, deployed to staging,
  demoed, docs/ADR updated if needed.

## Branches & commits
- Branch from `master`: `feature/<issue>-short-name`, `fix/<issue>-short-name`, `chore/...`.
- [Conventional Commits](https://www.conventionalcommits.org): `feat(api): add customer search`, `fix(web): ...`,
  `chore`, `docs`, `test`, `refactor`, `ci`.
- Keep pull requests small (ideally < 400 changed lines) and focused on one story.

## Pull requests
- Open a PR early (draft is fine). Fill in the template and link the issue (`Closes #12`).
- `master` is protected: CI must pass and one approval is required. Squash-merge.
- Reviewers look at: correctness, tests, security (authZ, input validation, secrets), naming, and whether the
  change fits the architecture (see `docs/adr`).

## Releases
- Every merge to `master` deploys to **staging** automatically.
- A release is a tag `vMAJOR.MINOR.PATCH` (SemVer). Tagging deploys the same image to **production** after a
  manual approval in the GitHub "production" environment. Write release notes in the GitHub Release.

## Code rules (enforced by tooling)
- C#: nullable reference types, warnings as errors, .NET analyzers, `dotnet format`.
- Architecture: `Api → Infrastructure → Domain`. Domain has no framework dependencies (architecture tests fail otherwise).
- Business rules live in the domain model, not in endpoints or components. The API validates everything, the UI
  validates for convenience.
- Angular: standalone components, signals, `OnPush`, one folder per feature, ESLint + Prettier.
- Never commit secrets, `.env` files, personal data or build output. CI runs a secret scan.
