# Product backlog

Create one GitHub issue per story (template "User story"), label it with its epic, and put it on the project
board. Estimates are story points (1, 2, 3, 5, 8). The order of the list is the priority.

Roles: **Owner**, **Manager**, **Receptionist**, **Staff** (stylist / technician).

---

## Release plan (updated after Sprint 8)

| Sprint | Goal |
|---|---|
| 5 | **Email and quality:** email outbox, emailed receipts, staff invitations, password reset, refunds, E2E tests in CI, Hebrew PDF font |
| 6 | **Reports and privacy:** revenue reports and dashboard, export/anonymize customer, stylist "my day" |
| 7 | **Leave the old app:** legacy data migration, reconciliation, go-live → `v1.0.0` |
| 8 | **Client portal (E8):** customers sign up, log in and book online |
| 9 | **Design refresh (E9):** new visual design for back office and client portal |

## Sprint 1: Walking skeleton ✅ done

| ID | Story | Pts |
|---|---|---|
| S1-1 | As a developer, I want a solution skeleton with CI so every change is built and tested automatically | 5 |
| S1-2 | As an owner, I want to sign in with email and password so only staff can use the back office | 5 |
| S1-3 | As a user, I want the app to work on desktop, tablet and phone | 3 |
| S1-4 | As an owner, I want to create, edit and archive services (name, duration, price) | 5 |
| S1-5 | As a receptionist, I want to see the services list but not change it | 2 |
| S1-6 | As a developer, I want every merge to `master` deployed to staging | 3 |

---

## Sprint 2: Staff and customers ✅ done (see [sprint notes](sprints/sprint-2.md))

Done: E2-1, E2-2, E2-4, E3-1, E3-2, E3-3, and E1-2 (change password). Carried over: E2-3 → Sprint 3; E1-1, E1-2 reset,
E1-3, E1-4 → Sprint 4; E3-4 → Sprint 5.

---

## Sprint 3: Scheduling ✅ done (see [sprint notes](sprints/sprint-3.md))

Done: E2-3, E4-1, E4-2, E4-3, E4-4 (via dialog; drag-and-drop later), E4-5 (front desk; stylist phone view needs
linked accounts → Sprint 4), E4-6.

---

## Sprint 4: Billing ✅ done (see [sprint notes](sprints/sprint-4.md))

Done: E1-3, E1-4, E5-1, E5-2, E5-3, E5-4 (PDF download). Moved to Sprint 5: E5-4 email, E1-1, E1-2 reset, E5-5,
Playwright E2E in CI, generated API client, Hebrew PDF font.

---

## Sprint 5: Email and quality ✅ done (see [sprint notes](sprints/sprint-5.md))

Done: E1-1, E1-2 reset, E5-4 email, E5-5, Playwright E2E in CI, Hebrew PDF font. Moved: generated API client →
technical backlog.

---

## Sprint 6: Reports and privacy ✅ done (see [sprint notes](sprints/sprint-6.md))

Done: E6-1, E6-2, E6-3, E6-4, E3-4, stylist "my day" (linked accounts), staff-only access for the back office
(prerequisite for E8).

---

## Sprint 7: Leave the old app ✅ done (see [sprint notes](sprints/sprint-7.md))

Done: E7-1, E7-2, E7-3, go-live runbook, v1.0.0 release notes. Waiting for the owner: tag `v1.0.0` (needs production
set up), import of the real old database.

---

## Sprint 8: Client portal ✅ done (see [sprint notes](sprints/sprint-8.md))

Done: E8-1 … E8-8. Moved: changing the sign-in email (via the salon for now), SMS reminders → Later.

---

## Sprint 9: Design refresh and languages ✅ done (see [sprint notes](sprints/sprint-9.md))

Done: E9-1 … E9-5. Moved: emails in the customer's language, native-speaker review, illustrations → Later.

---

## Sprint 10: Ready for go-live ✅ done (see [sprint notes](sprints/sprint-10.md))

Goal: customers get emails in their own language, dependencies are current, and the app sends a
Content-Security-Policy header. Done: E10-1 … E10-3.

---

## Epic E1: Identity and settings

- **E1-1** As an owner, I want to invite staff members by email with a role, so they get their own accounts. *(5)* ✅
  - Given I invite `anna@salon.com` as Receptionist, an invitation email is sent (Mailpit locally) and the link
    lets her set a password.
- **E1-2** As a user, I want to change my password and reset it if I forget it. *(3)* ✅
- **E1-3** As an owner, I want to edit the salon profile (name, address, phone, logo, time zone, currency). *(3)* ✅
- **E1-4** As an owner, I want to set the VAT rate with a "valid from" date, so past invoices keep their old rate. *(3)* ✅

## Epic E2: Staff

- **E2-1** As a manager, I want to add, edit and archive staff members. *(3)* ✅
- **E2-2** As a manager, I want to set each staff member's weekly working hours. *(5)* ✅
- **E2-3** As a manager, I want to record time off (vacation, sick day). *(3)* ✅
- **E2-4** As a manager, I want to choose which services each staff member can perform. *(2)* ✅

## Epic E3: Customers

- **E3-1** As a receptionist, I want to add and edit customers (name, phone, email, birthday, notes). *(3)* ✅
- **E3-2** As a receptionist, I want to search customers by name, phone or email as I type. *(3)* ✅
- **E3-3** As an owner, I want to archive a customer without losing their visit history. *(2)* ✅
- **E3-4** As an owner, I want to export or anonymize a customer's data on request (privacy law). *(3)* ✅

## Epic E4: Scheduling

- **E4-1** As a receptionist, I want a day calendar with one column per staff member. *(8)* ✅
- **E4-2** As a receptionist, I want to see free time slots for a service and staff member. *(8)* ✅
  - Slots respect working hours, time off, existing appointments and service duration.
- **E4-3** As a receptionist, I want to book an appointment for a customer in a free slot. *(5)* ✅
  - Two people booking the same slot at the same time: exactly one succeeds (database exclusion constraint).
- **E4-4** As a receptionist, I want to move (drag) or cancel an appointment. *(5)* ✅
- **E4-5** As staff, I want to see "my day" on my phone and mark appointments as checked in / completed / no-show. *(5)* ✅
- **E4-6** As a receptionist, I want the calendar to update live when a colleague books (SignalR). *(5)* ✅

## Epic E5: Billing

- **E5-1** As a receptionist, I want to create an invoice from completed appointments. *(5)* ✅
  - Invoice lines keep the service name, price and VAT rate at the time of sale.
- **E5-2** As a receptionist, I want to apply a discount (percent or amount) to an invoice. *(3)* ✅
- **E5-3** As a receptionist, I want to record a payment (cash, card, PayPal sandbox). *(5)* ✅
- **E5-4** As a customer, I want to receive a PDF receipt by email. *(5)* ✅
- **E5-5** As an owner, I want to refund a payment fully or partly. *(3)* ✅

## Epic E6: Reports (Sprint 6) ✅

- **E6-1** As an owner, I want revenue by day / week / month with a chart. *(5)* ✅
- **E6-2** As an owner, I want revenue and counts per service and per staff member. *(5)* ✅
- **E6-3** As an owner, I want to export reports to CSV, Excel and PDF. *(3)* ✅
- **E6-4** As an owner, I want a dashboard with today's bookings, revenue and no-shows. *(3)* ✅

## Epic E7: Legacy data migration (Sprint 7) ✅

Importer: `src/BeautySalon.LegacyImport` ([ADR 0010](adr/0010-legacy-import.md), [go-live runbook](go-live.md)).

- **E7-1** As an owner, I want my old customers, staff, services and appointments imported from the old database. *(8)* ✅
- **E7-2** As an owner, I want old receipts imported and marked as "legacy" with their original totals. *(5)* ✅
- **E7-3** As an owner, I want a reconciliation report (counts and totals, old vs new) before go-live. *(3)* ✅

## Epic E8: Client portal (Sprint 8) ✅

Prerequisite done in Sprint 6: back-office endpoints require a staff role (`backoffice` policy). Customer
accounts get their own `Customer` role and policies. Booking reuses the availability engine and the
no-double-booking constraints.

- **E8-1** As a visitor, I want to see the salon's services, prices and opening hours without logging in. *(3)* ✅
- **E8-2** As a customer, I want to sign up with email and password and confirm my email. *(5)* ✅
  - My account is linked to my customer record (matched by verified email or phone, or a new record is created).
- **E8-3** As a customer, I want to log in, log out and reset a forgotten password. *(3)* ✅
- **E8-4** As a customer, I want to book a service: pick a service, a staff member or "anyone", a day and a free time. *(8)* ✅
  - Same rules as the front desk (working hours, time off, no double-booking). Booking confirmation by email.
- **E8-5** As a customer, I want to see my upcoming and past appointments and cancel up to N hours before. *(5)* ✅
- **E8-6** As an owner, I want to set booking rules: how far ahead, minimum notice, cancellation window, auto-confirm or approve. *(3)* ✅
- **E8-7** As a customer, I want reminder emails the day before my appointment. *(3)* ✅
- **E8-8** As a customer, I want to edit my profile and marketing consent, and download or delete my data. *(3)* ✅

## Epic E9: Design refresh (Sprint 9)

- **E9-1** Design system: brand colours, typography, spacing, components documented in a living style guide (`/styleguide`, ADR 0012; replaces Storybook). *(5)* ✅
- **E9-2** Client portal visual design (mobile first): landing page, service cards, booking flow, account pages. *(8)* ✅
- **E9-3** Back-office polish: dashboard with real figures, calendar density options, empty states and illustrations. *(5)* ✅ (illustrations → Later)
- **E9-4** Accessibility pass (WCAG 2.2 AA): contrast, focus order, screen-reader labels; dark mode review. *(3)* ✅ (axe-core in CI)
- **E9-5** Hebrew/Russian UI with right-to-left layout (moved here from "Later"; ADR 0013). *(8)* ✅ (emails stay English → Later)

## Epic E10: Ready for go-live (Sprint 10)

- **E10-1** As a customer, I want emails in the language I use the app in (moved here from "Later"; ADR 0013). *(5)* ✅
  - Given I signed up with the app in Hebrew, my confirmation, booking and reminder emails are in Hebrew, right to left.
  - The front desk can set a customer's email language; the owner sets the salon's language for everyone else.
- **E10-2** As the team, we want dependencies current before go-live: merge the open Dependabot updates and stay on
  LTS lines (.NET 10, Node 24). *(3)* ✅
- **E10-3** As the owner, I want a Content-Security-Policy header, so injected scripts can't run (from the technical
  backlog; possible since ADR 0012 self-hosts fonts and icons; ADR 0014). *(3)* ✅

## Later (post-1.0)

- Illustrations for empty states (needs a designer or a licensed illustration set)
- Native-speaker review of the Hebrew and Russian texts before go-live
- SMS appointment reminders (email reminders done in Sprint 8; SMS needs a paid provider)
- PWA install for a front-desk tablet
- Multi-location support

## Technical backlog

- Generate the Angular API client from the OpenAPI document (instead of hand-written services); before Sprint 8
- Drag-and-drop rescheduling in the calendar
- OpenTelemetry tracing + free Grafana Cloud / Sentry error tracking
- Audit log (who changed what)
- ~~Content-Security-Policy header~~ → Sprint 10 (E10-3)
