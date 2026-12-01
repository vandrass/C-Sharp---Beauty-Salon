# Sprint 5: Email and quality

**Goal:** the app can send email reliably (receipts, invitations, password reset), money can be refunded, and every
pull request runs end-to-end browser tests.

## Done
| Story | Notes |
|---|---|
| E5-4 PDF receipt by email | "Email" on an invoice queues the receipt with the PDF attached; defaults to the customer's email |
| E1-1 Staff invitations | Staff → Login access: invite with a role; the link sets a password and links the account to the staff member. Only the Owner can invite Owners/Managers |
| E1-2 Password reset | "Forgot password?" on sign-in; always answers the same way (no account enumeration); link valid 1 day |
| E5-5 Refunds | Full or partial, with method and reason; the invoice is credited (status *Refunded* when fully refunded). A paid invoice can be voided once fully refunded |
| Hebrew PDF font | Lato + Noto Sans Hebrew embedded (OFL); Hebrew names render right-to-left |
| Playwright E2E in CI | Sign-in, booking → invoice → payment, staff, phone navigation; desktop and Pixel 7; runs against the Docker image |

Also: transactional email outbox with retries and dead-lettering (ADR 0008), data-protection keys stored in the
database (tokens survive restarts and work across instances), and a compose healthcheck so CI waits for a ready app.

## Moved to later
- **Generated API client from OpenAPI** → technical backlog (hand-written `*-api.ts` files are small and typed; revisit
  when the client portal adds a second consumer).
- **E3-4 Export/anonymize customer** → Sprint 6 (privacy) as planned.

## Review / demo
1. Staff → a staff member → **Login access** → invite as Receptionist. Open the `.eml` in `.mail/` (dev) and follow the
   link → set a password → you are signed in as that user.
2. Sign out → **Forgot password?** → the reset link arrives in `.mail/` → choose a new password.
3. Billing → a paid invoice → **Refund…** ₪20 → status and totals update; **Email** → the receipt with the PDF arrives.
4. Actions tab → the **End-to-end (Playwright)** job is green.

## Retrospective
- **Went well:** the outbox made email testable: integration tests capture messages and follow the links in them,
  so invitation and reset flows are tested end to end without a mail server.
- **Went well:** Playwright finally runs in CI; it found a strict-mode selector problem and a rate-limit clash that
  unit tests could not.
- **To improve:** the login rate limit (10/min) broke repeated browser runs. Now configurable
  (`RateLimiting:LoginPermitLimit`); only Development and the CI compose file raise it.
- **To improve:** a phone layout bug (the receipt field stretched tall because `mat-card` is a flex column) was only
  caught by screenshots. Rule for the `verify` skill: set `flex-direction` explicitly on flex rows inside `mat-card`.
