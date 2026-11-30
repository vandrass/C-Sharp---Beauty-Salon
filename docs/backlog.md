# Product backlog

Create one GitHub issue per story (template "User story"), label it with its epic, and put it on the project
board. Estimates are story points (1, 2, 3, 5, 8). The order of the list is the priority.

Roles: **Owner**, **Manager**, **Receptionist**, **Staff** (stylist / technician).

---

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

## Epic E1: Identity and settings

- **E1-1** As an owner, I want to invite staff members by email with a role, so they get their own accounts. *(5)*
  - Given I invite `anna@salon.com` as Receptionist, an invitation email is sent (Mailpit locally) and the link
    lets her set a password.
- **E1-2** As a user, I want to change my password and reset it if I forget it. *(3)*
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
- **E3-4** As an owner, I want to export or anonymize a customer's data on request (privacy law). *(3)*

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
- **E5-4** As a customer, I want to receive a PDF receipt by email. *(5)* (PDF download ✅, email → Sprint 5)
- **E5-5** As an owner, I want to refund a payment fully or partly. *(3)*

## Epic E6: Reports (Sprint 5)

- **E6-1** As an owner, I want revenue by day / week / month with a chart. *(5)*
- **E6-2** As an owner, I want revenue and counts per service and per staff member. *(5)*
- **E6-3** As an owner, I want to export reports to CSV, Excel and PDF. *(3)*
- **E6-4** As an owner, I want a dashboard with today's bookings, revenue and no-shows. *(3)*

## Epic E7: Legacy data migration (Sprint 6)

- **E7-1** As an owner, I want my old customers, staff, services and appointments imported from the old database. *(8)*
- **E7-2** As an owner, I want old receipts imported and marked as "legacy" with their original totals. *(5)*
- **E7-3** As an owner, I want a reconciliation report (counts and totals, old vs new) before go-live. *(3)*

## Later (post-1.0)

- Public online booking page for customers (with slot hold during checkout)
- Email/SMS appointment reminders to reduce no-shows
- Customer portal (my bookings, cancel/reschedule)
- PWA install for a front-desk tablet
- Hebrew / Russian UI with right-to-left layout
- Multi-location support

## Technical backlog

- Generate the Angular API client from the OpenAPI document (instead of hand-written services) → Sprint 4
- Playwright end-to-end tests in CI against the Docker image (high priority)
- Drag-and-drop rescheduling in the calendar
- OpenTelemetry tracing + free Grafana Cloud / Sentry error tracking
- Self-host fonts (no Google Fonts requests) for privacy
- Hebrew-capable font in PDF receipts (Noto Sans Hebrew) → Sprint 5
- Audit log (who changed what)
