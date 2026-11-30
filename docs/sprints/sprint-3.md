# Sprint 3: Scheduling

**Goal:** the front desk can see the day per staff member, find free times and book, move, check in, complete or
cancel appointments, without any chance of double-booking.

## Done
| Story | Notes |
|---|---|
| E2-3 Time off (carried over) | Whole days or part of a day; warns how many booked appointments are affected |
| E4-1 Day calendar, one column per staff member | Working hours shaded, time off striped, "now" line, one column at a time on phones |
| E4-2 Free time slots | Respects working hours, split shifts, time off, existing bookings (staff and customer); 15-min grid plus back-to-back starts |
| E4-3 Book in a free slot | Click a free time in the calendar or use "New appointment"; customer search, quick "new customer" |
| E4-4 Move or cancel | Reschedule via free-slot picker (optimistic concurrency); cancel with a reason |
| E4-5 Check in / complete / no-show | Status flow enforced on the server |
| E4-6 Live updates | SignalR: other open calendars refresh by themselves |

**Proof of "no double-booking":** PostgreSQL exclusion constraints + an integration test with 10 simultaneous
bookings of one slot: exactly one succeeds, nine get `409 slot_taken`.

## Not done / moved
- **Drag-and-drop rescheduling.** Rescheduling works through the dialog (which only offers free times). Drag-and-drop
  is a nice-to-have for a later sprint.
- **"My day" for stylists on their phone.** Needs user accounts linked to staff members, which come with invitations
  in Sprint 4. Staff accounts can already view the calendar read-only.
- **Generated Angular API client** (from the retrospective). Postponed again: the API surface changed a lot this
  sprint. Planned for the start of Sprint 4.

## Review / demo
1. Open two browser windows on the same day in the calendar.
2. Click a free time in one window and book. The other window shows the new appointment within a second.
3. Open the appointment, then check in, complete, or cancel it.
4. In Staff → Noa → Time off, add an afternoon off; the calendar shows it and booking that time is refused.

## Retrospective
- **Went well:** writing the domain tests first (availability, DST, booking rules) found the design gaps early.
  The only integration bug was technical: Npgsql only accepts UTC offsets, which the integration tests caught at once.
- **Went well:** browser checks at desktop and phone width caught a broken dialog layout on phones (action buttons
  squeezed off-screen), compact 30-minute blocks, and a mis-aligned time-off label.
- **To improve:** end-to-end checks are still a local Playwright script. Turning them into a proper Playwright suite
  in CI (against the Docker image) is now high on the technical backlog.
