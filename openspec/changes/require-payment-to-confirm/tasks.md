## 1. Model and rules

- [ ] 1.1 Add `ConfirmedAt` and `PaymentDueAt` to `Booking` and `EventRegistration`; migration sets `ConfirmedAt` for existing rows
- [ ] 1.2 Add `PaymentOptions.Deadline` (`Payments:Deadline`, default 24 h) and `PaymentConfirmation` rules (confirmed?, deadline with start clamp) with unit tests
- [ ] 1.3 Backup format: new columns, older backups import as confirmed

## 2. Services

- [ ] 2.1 Booking create/change and event bookings: set deadline or confirm in the saving transaction; clamp deadline on start change
- [ ] 2.2 Registration, mark as paid, wallet pay-later and budget charge: confirm when covered; record `booking confirmed` / `registration confirmed`
- [ ] 2.3 `PaymentExpiryService`: cancel expired entries with "not paid in time" through the existing cancel paths (wallet refund, freed place)
- [ ] 2.4 Emails: awaiting-payment block in confirmations, `BookingConfirmed`, `RegistrationConfirmed`, `PaymentExpired`; reminders only for confirmed entries

## 3. UI

- [ ] 3.1 Booking page, details page, "My bookings", "All bookings" (filter "awaiting payment")
- [ ] 3.2 Event page, participant list, registrations in my bookings
- [ ] 3.3 resx strings (en, de)

## 4. Tests and docs

- [ ] 4.1 Unit and bUnit tests for the touched services and pages
- [ ] 4.2 Bind the new and changed acceptance scenarios, list them in `covered-scenarios.txt`
- [ ] 4.3 Docs: booking, event and wallet feature pages, `Payments` configuration table, decision log entry
