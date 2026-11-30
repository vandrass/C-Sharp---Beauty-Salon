# Sprint 4: Billing

**Goal:** the salon can charge for completed appointments, with correct VAT, payments and a PDF receipt.

## Done
| Story | Notes |
|---|---|
| E1-3 Salon profile | Name, address, phone, email, business ID, currency, prices incl./excl. VAT, receipt footer |
| E1-4 VAT with "valid from" | Seeded 17% (2015-10-01) and 18% (2025-01-01); only future rates can be added or removed |
| E5-1 Invoice from completed appointments | "Create invoice" in the appointment dialog bundles that customer's completed visits of the day |
| E5-2 Discount | Percent or fixed amount on drafts |
| E5-3 Payments | Cash, card, bank transfer, other; partial payments; no overpaying; Unpaid / Partly paid / Paid |
| E5-4 PDF receipt (download) | Tax invoice / receipt via QuestPDF; text verified with `pdftotext` on Linux |

Also: gapless invoice numbers (tested with parallel issuing), void with reason, delete draft, billing list with
filters, and currency taken from the salon profile across the app.

## Moved to Sprint 5 (email and quality)
- **E5-4 (email part), E1-1 invitations, E1-2 password reset:** all need the same outgoing-email and outbox setup.
- **E5-5 Refunds.** A paid invoice can't be voided until refunds exist.
- **Playwright end-to-end tests in CI** and **generated API client** (retro actions, now overdue: first items of Sprint 5).
- **Hebrew-capable PDF font** (see ADR 0007).

## Review / demo
1. Calendar → open a booked appointment → **Complete** → **Create invoice**.
2. Apply a 10% discount → **Issue invoice** (gets the next number) → **Record payment** for part of the amount.
3. **PDF** opens the receipt; Billing → **Unpaid** shows the remaining balance.
4. Settings → schedule a future VAT rate; existing invoices are unchanged.

## Retrospective
- **Went well:** the money rules were unit-tested first (rounding, inclusive/exclusive VAT, discounts, rate dates),
  so the API and UI were plain wiring. The parallel-issue test proves numbering without relying on luck.
- **Went well:** the new `sprint`, `add-feature` and `verify` skills kept the work in the agreed order.
- **To improve:** global CSS class names (`.actions`, `.num`) clashed with page styles and Material's specificity
  twice. Rule added to the `verify` skill: page-specific class names (`invoice-actions`), and global helpers scoped
  (`table.table .num`).
- **To improve:** a test from Sprint 3 assumed it was alone (first SignalR event). Tests must filter for their own data
  because the suite runs in parallel.
