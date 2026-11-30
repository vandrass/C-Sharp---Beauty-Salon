# Deployment guide (free tier)

```
push to master ──► CI ──► image ghcr.io/<owner>/beauty-salon:sha-<commit> ──► Render STAGING  (automatic)
tag v1.2.3   ──► CI ──► same image                                    ──► Render PRODUCTION (manual approval)
```

## One-time setup

1. **GitHub**
   - Make the repository public (unlimited free Actions minutes) or watch the free-minute quota.
   - Settings → Branches: protect `master` (require PR, 1 approval, status checks `Backend (.NET)`,
     `Frontend (Angular)`, `Secret scan`, `Docker image builds`).
   - Settings → Environments: create `staging` and `production`. On `production` add yourself as a required reviewer.
   - After the first CD run, make the `beauty-salon` package public (Packages → package settings) so Render can pull it.
2. **Neon** (https://neon.tech): create a project, then two databases/branches: `staging` and `production`.
   Copy each connection string (`postgres://...?...sslmode=require`).
3. **Render** (https://render.com): create two *Web Services* → "Deploy an existing image" →
   `ghcr.io/<owner>/beauty-salon:master`, instance type *Free*, port `8080`, health check path `/health/ready`.
   Environment variables for each:

   | Variable | Staging | Production |
   |---|---|---|
   | `ASPNETCORE_ENVIRONMENT` | `Staging` | `Production` |
   | `DATABASE_URL` | Neon staging URL | Neon production URL |
   | `Seed__MigrateOnStartup` | `true` | `true` |
   | `Seed__DemoData` | `true` | `false` |
   | `Seed__OwnerEmail` / `Seed__OwnerPassword` | your test owner | the real owner (change the password after first login) |
   | `App__PublicUrl` | staging URL | production URL (used in email links) |
   | `Email__Mode` | `Smtp` (or `Disabled`) | `Smtp` |
   | `Email__FromAddress` / `Email__FromName` | sender | sender |
   | `Email__Smtp__Host` / `__Port` / `__UseStartTls` | SMTP provider (e.g. a free Brevo/Mailtrap plan) | same |
   | `Email__Smtp__Username` / `Email__Smtp__Password` | **secret** | **secret** |

   Copy each service's **Deploy Hook** URL.
4. **GitHub environment secrets/variables**
   - `staging` environment: secret `RENDER_DEPLOY_HOOK` (staging hook), variable `STAGING_URL`.
   - `production` environment: secret `RENDER_DEPLOY_HOOK` (production hook), variable `PRODUCTION_URL`.

## Releasing
```bash
git switch master && git pull
git tag v0.1.0 -m "Sprint 1: walking skeleton"
git push origin v0.1.0     # approve the production deployment in the Actions tab
```

## Rollback
Re-run the production job of the previous release tag, or in Render redeploy the previous image
(`ghcr.io/<owner>/beauty-salon:sha-<previous-commit>`). Database migrations must stay backward compatible
for one release (expand → migrate → contract) so a rollback never needs a down-migration.

## Run the production image locally
```bash
docker compose --profile app up --build    # http://localhost:8080
```
