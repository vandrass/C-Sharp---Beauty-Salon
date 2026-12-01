# 0008. Email through a transactional outbox; invitations and resets with Identity tokens

- Status: accepted
- Date: 2026-11-30

## Context
Receipts, staff invitations and password resets need email. Sending from the request is fragile: the SMTP server can
be slow or down, and an email can go out for a change that is then rolled back (or vice versa). The free hosting
plan (ADR 0005) has no message broker. Reset and invitation links must stay valid across restarts and instances.

## Decision
- **Outbox table** `outbox_messages` (jsonb payload). Endpoints call `IEmailOutbox.Enqueue` and the message is saved
  in the **same transaction** as the business change.
- **`OutboxProcessor`** (hosted service) polls, claims rows with `FOR UPDATE SKIP LOCKED` (safe with several
  instances), sends, and retries with exponential backoff; after `Email:MaxAttempts` (5) the row is dead-lettered
  with its last error.
- **Attachments are rendered at send time** from a reference (e.g. invoice id), not stored as blobs.
- **Transports** (`Email:Mode`): `Pickup` (writes `.eml` files; development), `Smtp` (MailKit; Mailpit or any free
  SMTP provider), `Disabled` (default in `appsettings.json`, so nothing is sent by accident).
- **Accounts:** invitations and resets use ASP.NET Core Identity tokens (3-day lifespan for invitations, 1 day for
  resets) protected by Data Protection keys **stored in PostgreSQL**. Forgot-password always returns 202.
  An invited account is linked to its staff member (`AppUser.StaffMemberId`, unique).

## Consequences
- Email is at-least-once: a crash after sending but before marking can send twice. Acceptable for receipts and links.
- Delivery takes up to one poll interval (5 s).
- The same outbox will carry booking confirmations and reminders for the client portal (Epic E8).
