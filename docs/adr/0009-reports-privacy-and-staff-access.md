# 0009. Revenue reporting, privacy requests and staff-only access

- Status: accepted
- Date: 2026-12-01

## Context
The owner needs revenue figures, the salon must answer privacy requests (access and erasure), stylists need their own
phone view, and the client portal (Epic E8) will add customer accounts to the same Identity store.

## Decision
**Revenue.**
- Revenue counts issued invoices only (no drafts or void invoices), as `total − refunded`, dated by **issue date**
  (salon-local). This matches the tax invoices.
- A refund given later lowers the revenue of the invoice's issue date. That is simple and reconciles with the invoice
  list; a cash-flow report by payment/refund date can come later if needed.
- Per service and per staff member, an invoice's revenue is **shared over its lines in proportion to their amounts**
  (`Revenue.Allocate`, rounding difference on the largest line). Discounts and refunds are therefore spread fairly,
  and the breakdowns always add up to the total.
- Breakdowns use the names **snapshotted on the invoice**, so history doesn't change when a service or staff member
  is renamed.
- Reports are computed on request from the invoice tables: a salon has thousands of invoices a year, not millions.
  The range is capped at 400 days. No reporting tables or materialized views until they are needed.
- Exports are CSV (UTF-8 BOM, cells starting with `= + - @` are prefixed to prevent formula injection), Excel via
  ClosedXML (MIT), and PDF via QuestPDF.
- Revenue and reports are Owner/Manager only (`reports.view`). The dashboard leaves out money figures for other roles.

**Privacy (E3-4).** Owner only (`customers.privacy`).
- *Access:* a JSON export of the profile, appointments and issued invoices.
- *Erasure:* the customer is **anonymized, not deleted**, in one transaction:
  - the profile is cleared and archived (`anonymized_at`); a check constraint still requires a phone or email
    unless the customer is anonymized;
  - appointment notes are erased;
  - the invoice contact snapshot (phone, email) is erased;
  - outbox emails to their addresses are deleted.
  
  Issued invoices **keep the customer name** because tax law requires it. Anonymization can't be undone, and the
  record can't be edited or restored afterwards.

**Staff-only access.**
- A `backoffice` policy (Owner, Manager, Receptionist, Staff) replaces "any signed-in user" on every back-office
  endpoint and on the calendar hub.
- An account without a staff role, such as a future customer, gets 403 everywhere in the back office.
- A Staff user linked to a staff member (by invitation, ADR 0008) can read `/my/day` and check in, complete or mark
  no-show **their own** appointments. Booking, rescheduling and cancelling stay with the front desk.

## Consequences
- The client portal can add a `Customer` role without touching back-office endpoints.
- Reports can be slow beyond a few hundred thousand invoices. Revisit with pre-aggregated daily totals then.
- Demo data includes 90 days of invoiced history (development only) so reports are meaningful in a demo.
