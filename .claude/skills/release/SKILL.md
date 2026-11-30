---
name: release
description: Tag a release and deploy it (GHCR image → Render staging/production), check health, and roll back if needed. Use when asked to release, deploy, tag a version or roll back.
---

# Release and deploy

Pipeline (`.github/workflows/cd.yml`, guide in `docs/deployment.md`):
```
merge to master → CI → image ghcr.io/<owner>/beauty-salon:sha-<commit> → Render STAGING (automatic)
tag vX.Y.Z      → CI → same image                                   → Render PRODUCTION (manual approval)
```

## Before tagging
- `master` CI is green and staging was checked (log in, open the pages changed this sprint).
- Database migrations in this release are backward compatible (see `db-migration`, expand/contract).
- Version: SemVer. While pre-1.0, bump MINOR per sprint (`v0.4.0`), PATCH for fixes.

## Tag (only when the user asks for a release)
```bash
git fetch origin && git switch master && git pull
git tag -a v0.4.0 -m "Sprint 4: billing"
git push origin v0.4.0
```
Then the user approves the `production` environment in the GitHub Actions run. Create a GitHub Release with notes
(highlights per story, migrations, known issues), e.g. via `gh api repos/{owner}/{repo}/releases`.

## Verify
`curl -fsS https://<production-url>/health/ready`. The CD job also smoke-tests this.
Free Render instances sleep, so the first request can take ~30–60 s.

## Roll back
Redeploy the previous image: re-run the previous tag's production job, or in Render deploy
`ghcr.io/<owner>/beauty-salon:sha-<previous-commit>`. No down-migrations: the previous version must work with the
current schema (that's why migrations are expand/contract).

## Not set up yet?
If `RENDER_DEPLOY_HOOK` / environments are missing, the CD job skips deploys with a warning. Point the user to
`docs/deployment.md` (Render + Neon accounts are theirs to create).
