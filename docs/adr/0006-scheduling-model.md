# 0006. Scheduling model: one service per appointment, overlaps prevented by the database

- Status: accepted
- Date: 2026-11-30

## Context
The core risk of a booking system is double-booking: two receptionists (or, later, an online customer and the
front desk) taking the same time at the same moment. Times must also stay correct across daylight-saving changes,
and the calendar shows wall-clock times in the salon's time zone.

## Decision
- **One appointment = one service, one staff member, one customer.** A visit with several services is several
  back-to-back appointments. (The plan's `appointments` + `appointment_items` split is postponed until online
  multi-service booking needs it.)
- **Snapshots:** service name, duration and price are copied into the appointment when booked.
- **Time:** instants are stored as UTC (`timestamptz`). The API accepts and returns salon-local date + time
  (`Salon:TimeZone`, IANA id, default `Asia/Jerusalem`). Working hours are wall-clock times. Local times that don't
  exist (the hour skipped when clocks go forward) are rejected.
- **No overlaps, enforced by PostgreSQL:** two exclusion constraints (`btree_gist`) forbid overlapping
  `Booked`/`CheckedIn`/`Completed` appointments for the same staff member and for the same customer. Violations
  map to `409 appointment.slot_taken` / `appointment.customer_busy`.
- **Other rules in the domain** (`BookingRules`): the staff member must be qualified, the appointment must fit
  inside a working period and outside time off, start on a 5-minute step, and not be in the past (15-minute
  grace for walk-ins).
- **Availability** (`Availability.FreeSlots`): working periods minus time off and blocking appointments (staff's
  and the customer's), offered on a 15-minute grid plus the exact end of each previous appointment.
- **Status flow:** Booked → CheckedIn → Completed; Booked/CheckedIn → Cancelled; Booked → NoShow (after start).
- **Live updates:** after every change the API sends `calendarChanged { dates }` over SignalR (`/hubs/calendar`);
  open calendars for those dates reload.

## Consequences
- Race-free without application locks; proven by a test that fires 10 parallel bookings for one slot.
- Requires the `btree_gist` extension (available on Neon, Supabase, Azure and standard PostgreSQL).
- Rescheduling across a DST change keeps the wall-clock time, which is what salons expect.
- With several API instances, SignalR needs a backplane (e.g. Redis) or Azure SignalR; one instance is fine for now.
