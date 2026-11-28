# 0002. PostgreSQL instead of MariaDB/MySQL

- Status: accepted
- Date: 2026-11-28

## Context
The legacy app uses MariaDB with no protection against double-booking. Scheduling is the core of the product.

## Decision
Use PostgreSQL (EF Core + Npgsql). Snake-case naming, `numeric(12,2)` for money, `timestamptz` (UTC) for time,
`xmin` as the optimistic-concurrency token, ICU case-insensitive collation for unique names.

## Consequences
- Exclusion constraints (`EXCLUDE USING gist`) can prevent overlapping appointments in the database itself (Sprint 3).
- Free managed hosting is available (Neon, Supabase).
- Legacy data must be migrated with an ETL step (planned, see the modernization plan §6).
