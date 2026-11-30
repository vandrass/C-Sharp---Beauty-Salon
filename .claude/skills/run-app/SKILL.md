---
name: run-app
description: Start the Beauty Salon app locally (PostgreSQL, .NET API, Angular UI) and sign in. Use when asked to run, start, demo or screenshot the app, or before checking a change in the browser.
---

# Run the app locally

## 1. Database
Prefer Docker:
```bash
docker compose up -d db            # PostgreSQL 17 on :5432 (user salon / salon_dev_password, db beauty_salon)
```
No Docker (e.g. a cloud container with a local PostgreSQL install):
```bash
service postgresql start
su postgres -c "psql -c \"CREATE ROLE salon LOGIN PASSWORD 'salon_dev_password' CREATEDB;\"" || true
su postgres -c "psql -c \"CREATE DATABASE beauty_salon OWNER salon;\"" || true
```

## 2. API (http://localhost:5065)
```bash
dotnet run --project src/BeautySalon.Api --launch-profile http
```
In `Development` it migrates the database and seeds the owner account, demo services, staff, customers and a week of
appointments (`appsettings.Development.json` → `Seed`). Health: `curl localhost:5065/health/ready`. API docs:
http://localhost:5065/scalar. To run it in the background: `nohup dotnet run ... > /tmp/api.log 2>&1 &` and poll `/health/live`.

## 3. Frontend
Development with hot reload (http://localhost:4200, proxies `/api` and `/hubs` to :5065):
```bash
cd frontend && npm install && npm start
```
Production-like (one origin, served by the API on :5065):
```bash
(cd frontend && npx ng build) && rm -rf src/BeautySalon.Api/wwwroot && cp -r frontend/dist/frontend/browser src/BeautySalon.Api/wwwroot
```
`wwwroot` is git-ignored.

## 4. Sign in
`owner@salon.local` / `ChangeMe-Dev-123` (Owner role). Other roles: create users in an integration test or via the
DbInitializer; staff invitations come in Sprint 4.

## Gotchas
- Port 5065 busy: `pkill -f BeautySalon.Api`.
- `Connection refused` on 5432: PostgreSQL stopped (cloud containers recycle); start it again.
- Demo appointments are only seeded when the `appointments` table is empty. To reset everything:
  `psql -h localhost -U salon -d postgres -c "DROP DATABASE beauty_salon WITH (FORCE); CREATE DATABASE beauty_salon;"`.
- The production Docker image: `docker compose --profile app up --build` → http://localhost:8080.
