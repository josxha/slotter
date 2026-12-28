## 1. Model and migration

- [x] 1.1 Add `Event.AnnouncedFreePlaces`; migration (deletes stored `WaitingListPromoted` templates); backup format 21
- [x] 1.2 Minute job releases existing waiting entries once: refund wallet payments, clear fee, answers and budget

## 2. Services

- [x] 2.1 Joining without questions, payment or reservation
- [x] 2.2 Remove promotion; the minute job compares free places with `AnnouncedFreePlaces`, sends `WaitingListPlaceFree` and records `waiting list notified`
- [x] 2.3 Registering ends the user's waiting entry ("registered")
- [x] 2.4 Remove positions, `WaitingListPromoted`, budget reservations and wallet payments for waiting entries; reserved amount out of budget sums

## 3. UI

- [x] 3.1 Event page: "Notify me when a place becomes free", "Stop notifications", registration form for listed users when a place is free
- [x] 3.2 Events overview, my bookings, participant list without positions and answers; budget page without reserved
- [x] 3.3 resx strings (en, de), email texts

## 4. Tests and docs

- [x] 4.1 Unit and bUnit tests for the touched services and pages
- [x] 4.2 Rebind the changed acceptance scenarios, update `covered-scenarios.txt`
- [x] 4.3 Docs: events, budgets and wallets feature pages; decision log entry
