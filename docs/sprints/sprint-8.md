# Sprint 8: Client portal

**Goal:** customers can sign up, sign in and book online, under rules the owner controls ([ADR 0011](../adr/0011-client-portal.md)).

## Done
| Story | Notes |
|---|---|
| E8-1 Public catalog | `/book`: salon details, opening hours, services with prices, staff first names, free times. No sign-in, rate-limited |
| E8-2 Sign up + confirm email | Never reveals whether an email is registered. The account links to the customer record only by **confirmed** email |
| E8-3 Log in / out / reset | Shared sign-in page routes by role; resend confirmation; password reset reused |
| E8-4 Book online | Service → "Anyone" or a staff member → day → time. Same rules as the front desk; the database still prevents double-booking. The choice is kept in the URL, so it survives "sign in to book" |
| E8-5 My appointments + cancel | Upcoming and past. Cancel inside the window; after it, "please call the salon" |
| E8-6 Booking rules | Settings → Online booking: on/off, days ahead, minimum notice, cancellation window, **approve each booking**. Requests hold the slot; Confirm/Decline in the calendar; the customer is emailed |
| E8-7 Reminders | "See you tomorrow" email for every customer with an email (portal or front desk), once, only for bookings made at least a day ahead |
| E8-8 Profile and data | Edit details and marketing consent, download my data (JSON), delete my account (password; cancels upcoming visits, anonymizes, removes the login) |

Also:
- Customer accounts are walled off from the back office (403, and a redirect in the UI).
- A shorter calendar block no longer squashes the customer name.

## Not done / moved
- **Changing the sign-in email** goes through the salon for now. It needs re-confirmation of the new address.
- **SMS reminders:** they need a paid provider. Kept in "Later".

## Review / demo
1. Open `/book` signed out: pick a service, a day and a time, then **Sign in to book** → **Create an account**.
2. Open the confirmation email in `.mail/`, book, then see it under **My appointments**.
3. As the owner, turn on **Approve each booking** in Settings, book again as the customer, and **Confirm** the
   request in the calendar. The customer gets "Confirmed".
4. Customer → **My profile**: change the phone number, download your data, delete the account.

## Retrospective
- **Went well:** the Sprint 6 staff-only policy made the security wall a one-line rule, and tests prove it
  (customers get 403 on every back-office endpoint).
- **Went well:** the scripted browser flow found three bugs that no unit test could:
  - a selection reset on load;
  - the portal layout swallowing `/`;
  - a squashed calendar label.
- **To improve:** the push hook required pushing part B into PR #19 (only one branch is allowed), so the PR
  grew past the size guideline. Action: when a sprint needs two PRs, wait for the first to merge before
  committing the second part.
- **To improve:** scripted text replacements silently missed after Prettier reformatted a template (the "My profile"
  menu item and staff chips). Action: replacement scripts assert that the old text exists.
- **To improve:** the global `.actions` class clashed again. The rule is in the `verify` skill; it has to be
  applied to new pages too.
