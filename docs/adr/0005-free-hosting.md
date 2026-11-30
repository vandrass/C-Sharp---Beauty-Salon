# 0005. Free hosting: GHCR + Render + Neon

- Status: accepted
- Date: 2026-11-28

## Context
Learning project with a zero budget that should still have real staging and production environments.

## Decision
- CI/CD: GitHub Actions (free for public repositories).
- Images: GitHub Container Registry. One image per commit, promoted unchanged from staging to production.
- App hosting: Render free web services (one for staging, one for production) deployed from the image via deploy hooks.
- Database: Neon free PostgreSQL (one project, `staging` and `production` branches/databases).
- Migrations run on application start (`Seed__MigrateOnStartup=true`) because the free tier has no pre-deploy step.

## Consequences
- Costs nothing. Free services sleep when idle, so the first request after a pause is slow (~30–60 s).
- Migrations at startup are acceptable for one instance; with several instances, switch to a migration bundle
  run as a separate CI step before deployment.
- Free tiers change; re-check the providers' limits before relying on them.
