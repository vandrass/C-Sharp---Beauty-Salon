# Sprint 6: Reports and privacy

**Goal:** the owner sees how the salon is doing, customer privacy requests can be handled, and stylists see their own
day.

## Done
| Story | Notes |
|---|---|
| E6-4 Dashboard | Today's appointments by status, next up, no-shows; revenue today and month-to-date vs the same days last month, unpaid balance, 14-day chart (Owner/Manager) |
| E6-1 Revenue by day / week / month | Presets (last 30 days, this/last month, this year) or a custom range; bar chart with tooltip and a table view |
| E6-2 Per service and staff member | Invoice revenue shared over lines so breakdowns add up to the total (ADR 0009) |
| E6-3 Export | CSV (formula-safe), Excel (3 sheets) and PDF |
| E3-4 Export / anonymize customer | JSON download; anonymize erases profile, appointment notes, invoice contact and queued emails; invoices keep the name |
| Stylist "my day" (E4-5 follow-up) | Linked Staff accounts see their own day on the phone and check in / complete / no-show their own appointments, live |

Also:
- **Staff-only access:** every back-office read now requires a staff role (`backoffice` policy). This is the
  prerequisite for customer accounts in Sprint 8.
- **Demo data:** 90 days of invoiced history.
- **E2E:** new dashboard and reports specs.

## Not done / moved
- **Generated API client:** still in the technical backlog; do it before the client portal (Sprint 8).
- **Cash-flow report** (by payment/refund date): not requested yet; noted in ADR 0009.

## Review / demo
1. Sign in as the owner. The dashboard shows today, revenue and the last 14 days.
2. **Reports:** switch to *This year* → *Month*, hover a bar, **Show table**, then **Export → Excel**.
3. **Customers** → ⋮:
   1. **Download data**.
   2. **Anonymize…** → the customer shows as *Anonymized*.
   3. The invoice still has their name but no email.
4. Staff → Dana → **Login access** → invite as *Staff*, then accept the invite from `.mail/`. On a phone,
   **My day** → **Check in** → **Complete**.

## Retrospective
- **Went well:** the integration tests caught a database check constraint that would have made anonymization fail in
  production. The domain unit tests alone could not.
- **Went well:** screenshots caught a misleading number ("−98% vs last month" on the 1st). The comparison now uses the
  same days of last month.
- **To improve:** changing the dashboard heading broke the E2E sign-in helper. Fixed: the helper now waits for the
  navigation, not page copy.
- **To improve:** running the E2E suite repeatedly against one database exposed two older test races. One test filled a
  field before navigation finished; another opened "the first Shira appointment" left by an earlier run. Fixed: tests
  wait for the new page and use the booked time from the API response. Rule: an E2E test only touches data it created.
- **To improve:** the sprint PR grew to about 3,300 changed lines (without migrations), over the ~2,000 guideline. Action
  for Sprint 7: open one PR for the importer (backend) and one for the reconciliation UI.
- **To improve:** the seed data can't assume an empty database. Seeding now checks for existing bookings in its window.
