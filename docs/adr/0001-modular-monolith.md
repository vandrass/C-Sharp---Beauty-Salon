# 0001. Modular monolith with vertical slices

- Status: accepted
- Date: 2026-11-28

## Context
A salon has 5–20 staff and a few hundred appointments a day. Even a multi-salon product would stay at a few
requests per second. The team is one developer learning the stack.

## Decision
One deployable ASP.NET Core application with three projects (`Domain`, `Infrastructure`, `Api`). Features are
vertical slices (`Features/<Module>/...`: endpoints, contracts, handler logic together). Modules (Catalog, Staff,
Customers, Scheduling, Billing, Reporting) do not read each other's tables. Architecture tests enforce the
dependency rule `Api → Infrastructure → Domain`.

## Consequences
- One build, one deployment, one database: simple to run, test and debug.
- No network calls between modules, no distributed transactions.
- If a module ever needs independent scaling, its boundary already exists and it can be extracted.
