## 1. Model and migration

- [ ] 1.1 Add `Event.FreePlaceNoticeDueAt`; migration
- [ ] 1.2 Startup data step: release reservations, refund wallet payments and clear answers of existing waiting entries

## 2. Services

- [ ] 2.1 Joining without questions, payment or reservation
- [ ] 2.2 Remove promotion; freeing operations set the notice; `WaitingListService` sends `WaitingListPlaceFree` and records `waiting list notified`
- [ ] 2.3 Registering ends the user's waiting entry ("registered")
- [ ] 2.4 Remove positions, `WaitingListPromoted`, budget reservations and wallet payments for waiting entries; reserved amount out of budget sums

## 3. UI

- [ ] 3.1 Event page: "Notify me when a place becomes free", "Stop notifications", registration form for listed users when a place is free
- [ ] 3.2 Events overview, my bookings, participant list without positions and answers; budget page without reserved
- [ ] 3.3 resx strings (en, de), email texts

## 4. Tests and docs

- [ ] 4.1 Unit and bUnit tests for the touched services and pages
- [ ] 4.2 Rebind the changed acceptance scenarios, update `covered-scenarios.txt`
- [ ] 4.3 Docs: events, budgets and wallets feature pages; decision log entry
