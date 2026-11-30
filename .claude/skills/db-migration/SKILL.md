---
name: db-migration
description: Create, review and apply EF Core migrations for PostgreSQL in this repo, including raw-SQL constraints and safe (expand/contract) schema changes. Use whenever an entity, EF configuration or database constraint changes.
---

# Database migrations

```bash
dotnet tool restore
dotnet ef migrations add <PascalCaseName> -p src/BeautySalon.Infrastructure -s src/BeautySalon.Api -o Persistence/Migrations
```

## Review the generated file (always)
- Table/column names are snake_case (naming convention is applied automatically).
- No unintended drops or renames (EF turns a rename into drop + add: fix it with `RenameColumn` by hand).
- Things EF can't express go in `migrationBuilder.Sql(...)` inside `Up`, e.g. the exclusion constraints in
  `*_Scheduling.cs` (they need the `btree_gist` extension, declared in `AppDbContext`). Put matching names in a
  constants class if the API maps their errors (see `AppointmentConstraints`).
- `Down` should reverse `Up` where reasonable.

## Apply and test
```bash
# throw-away database to prove the migration applies from scratch:
psql -h localhost -U salon -d postgres -c "DROP DATABASE IF EXISTS mig_check" -c "CREATE DATABASE mig_check"
dotnet ef database update -p src/BeautySalon.Infrastructure -s src/BeautySalon.Api \
  --connection "Host=localhost;Database=mig_check;Username=salon;Password=salon_dev_password"
psql -h localhost -U salon -d mig_check -c "\d <table>"
dotnet test                       # integration tests migrate a fresh database too
```
The app migrates on startup when `Seed:MigrateOnStartup=true` (development, and the free Render tier; ADR 0005).

## Safe changes for a running system (expand → migrate → contract)
1. **Expand:** add new nullable columns/tables and keep the old ones. Deploy.
2. **Migrate:** backfill data (SQL in a migration, or a one-off job), switch code to the new shape. Deploy.
3. **Contract:** drop the old columns in a later release.
So any release can be rolled back by redeploying the previous image, without a down-migration.

## Rules
- Never edit a migration that has been merged to `master`; add a new one.
- Generated migration files are excluded from analyzers (`.editorconfig`); don't reformat them by hand.
