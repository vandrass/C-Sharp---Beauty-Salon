# Sprint 2: Staff and customers

**Goal:** the salon can record who works there (and when) and who its customers are, so Sprint 3 can book
appointments.

## Done
| Story | Notes |
|---|---|
| E3-1 Add and edit customers | Phone or email required. Phones stored as digits, shown as `050-123-4567` |
| E3-2 Search customers as I type | Name in either order, phone digits in any format (`052 333` finds `0523334455`), email. Paged |
| E3-3 Archive customers | History is kept; undo from the snackbar |
| E2-1 Add, edit, archive staff | Calendar colour per person (used by the Sprint 3 calendar) |
| E2-2 Weekly working hours | Days off, split shifts (up to 3 periods per day), 5-minute steps, overlap checks on both client and server |
| E2-4 Services per staff member | Only active services can be assigned; used later to offer only qualified staff |
| E1-2 (part) Change password | Other sessions are signed out; this one stays signed in |

## Carried over
- **E2-3 Time off.** Moved to the start of Sprint 3, because availability needs it.
- **E1-1 Staff invitations, E1-2 password reset.** These need outgoing email; planned with the email outbox in Sprint 4.
- **E1-3 Salon profile, E1-4 VAT with "valid from".** Moved to Sprint 4 (Billing) where they are first needed.
- **E3-4 Export / anonymize customer.** Moved to Sprint 5.

## Review / demo
On staging: open *Staff → Maya Mizrahi* (split shift on Sunday), search customers by a partial phone number, and add
a customer without phone or email to see the rule.

## Retrospective
- **Went well:** the domain rules (working hours) live in one place on the server and are mirrored in a small pure
  TypeScript module, so both sides are unit-tested with the same cases.
- **Went well:** `dotnet format` in CI caught an import-ordering issue before review.
- **To improve:** the Angular API services are still hand-written. Generating them from the OpenAPI document is
  now worth it (5 resources); added to Sprint 3.
- **To improve:** moving list styles to global CSS briefly broke the table border (specificity). Visual checks of
  every page at phone and desktop width are now part of the Definition of Done.
