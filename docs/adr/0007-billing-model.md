# 0007. Billing: snapshot invoices, effective-dated VAT, gapless numbering

- Status: accepted
- Date: 2026-11-30

## Context
The legacy app stored only a check total and recalculated history from *current* prices and VAT, so past revenue
changed whenever a price or the VAT rate changed (Israel moved from 17% to 18% on 2025-01-01). Tax invoices also
need sequential numbers without gaps.

## Decision
- **Invoice aggregate** (Billing module) with lines (one per completed appointment) and payments.
  Lines copy service name, price, local date and staff name. Totals (`subtotal`, `discount_amount`, `net_amount`,
  `tax_amount`, `total`, `paid_amount`) are stored, not only computed, so reports can sum them in SQL.
- **Lifecycle:** Draft (editable, deletable, no number) → Issued (frozen, takes payments) → Void (number stays used,
  appointments become billable again; not allowed once paid; refunds come later).
- **VAT:** `tax_rates(percent, valid_from)`; the rate valid on the **issue date** is applied at issue. Only future rates
  can be added or deleted. The salon chooses whether prices include VAT (default yes, as consumer prices in Israel/EU).
  Rounding: commercial (away from zero) to 2 decimals on the invoice total; VAT is derived from the rounded total.
- **Numbering:** `YYYY-NNNN`, per year, reserved with an `INSERT … ON CONFLICT DO UPDATE … RETURNING` on
  `invoice_counters` **inside the issuing transaction**. The row lock serializes concurrent issues; a rollback also
  rolls back the counter, so there are no gaps. Unique indexes on `number` and `(year, sequence)` as a final guard.
- **One appointment, one active invoice:** unique partial index on `invoice_lines(appointment_id) WHERE active`.
- **PDF:** QuestPDF (Community licence: free below USD 1M revenue), rendered on request from the stored snapshot.

## Consequences
- Historical invoices and reports never change after issue; tested with VAT-date cases and a parallel-issue test.
- The issue endpoint uses an explicit transaction wrapped in EF Core's execution strategy (required with retry-on-failure).
- QuestPDF's bundled Latin font has no Hebrew glyphs: Hebrew names would not render. Add a Hebrew-capable font
  (e.g. Noto Sans Hebrew) before using Hebrew data (backlog).
- Israeli "allocation numbers" (Invoices Israel model) for large B2B invoices are out of scope for a salon's consumer receipts.
