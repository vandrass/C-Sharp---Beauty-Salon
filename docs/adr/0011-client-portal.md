# 0011. Client portal: customer accounts, online booking rules and booking requests

- Status: accepted
- Date: 2026-12-01

## Context
Epic E8 lets customers sign up, sign in and book online. Customer accounts share the Identity store and the API
with staff, so they must never reach back-office data. The owner wants control over online bookings: how far
ahead, minimum notice, a cancellation window, and optionally approving each booking. The no-double-booking
guarantee (ADR 0006) must keep holding with customers booking at the same time as the front desk.

## Decision
- **Roles and access:**
  - A `Customer` role, outside `Roles.StaffRoles`. Invitations can't grant it.
  - The `backoffice` policy (Sprint 6) excludes it, so every staff endpoint answers 403.
  - Portal endpoints (`/api/portal/*`) require the `portal` policy and only touch the caller's own records:
    another customer's appointment is "not found".
- **Sign-up never reveals whether an email is registered:**
  - It always answers 202, after the input is validated.
  - A new address gets a confirmation link. An address with an account gets a "you already have an account" email.
  - Sign-up details wait on the unconfirmed account (a user claim) until the email is confirmed.
- **The account links to a customer record only on email confirmation.**
  - It links to the existing customer with that address (not anonymized, not linked to another account; an
    archived one is restored). Otherwise a new record is created.
  - Phone numbers are not used to match, because they are not verified.
  - Unconfirmed accounts can't sign in. After the right password, the answer is `account.email_not_confirmed`.
- **Public catalog** (`/api/public/*`, anonymous, rate-limited):
  - salon details, opening hours (earliest start and latest end of anyone working, per weekday) and active
    services with the **first names** of the staff who perform them;
  - free times from the same availability engine as the front desk, filtered by the online rules.
- **Online rules** (`OnlineBookingPolicy`, one row, edited by Owner/Manager):
  - enabled, max days ahead (60), minimum notice (120 min), cancellation window (24 h), requires approval (off);
  - they bind only customers; the front desk keeps its own rules.
- **Requests:**
  - With approval on, an online booking is `Requested`. It is **blocking**: it holds the slot, and the exclusion
    constraints now include it (migration `ClientPortal`).
  - The front desk confirms it (→ `Booked`) or declines it (→ `Cancelled` with a reason). The customer gets an email
    either way.
- **"Anyone"** picks the first qualified staff member free at that time. The database still settles races (409).
- **Emails go through the outbox (ADR 0008):** confirm email, account exists, booking received, request decision.

## Consequences
- The back office must show requests and let the front desk act on them (Sprint 8b UI).
- Customers see only first names and their own data.
- **Reminders (E8-7):** a background job queues one "see you tomorrow" email per confirmed appointment that was booked
  at least a day ahead, marked by `appointments.reminder_sent_at`. It is turned off with `Reminders__Enabled=false`.
- **Profile (E8-8):** customers edit their details and consent, and download their data (the same JSON the owner
  gets). They can delete their account: confirmed with the password, upcoming visits are cancelled, the record is
  anonymized (ADR 0009), and the login is deleted.
- Cancelling online after the window closes is refused. The customer is told to call the salon, and the front desk
  can still cancel.
