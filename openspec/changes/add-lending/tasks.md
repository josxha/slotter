# Tasks

## 1. Price per week

- [ ] 1.1 Add `PriceUnit.Week`, `Booking.PricePerWeek`, week sum in `ResourceRules` and total in booking pricing; verify with `ResourceRulesTests` and `BookingServiceTests` (scenarios "Price per week", "Week price without value").
- [ ] 1.2 Third unit in `PriceField` for resource, group and option value forms; verify with bUnit form tests.

## 2. Lending settings

- [ ] 2.1 Lending settings in `ResourceSettings` with override group `Lending`, validation of late fee; verify with `ResourceServiceTests`/`ResourceGroupServiceTests` ("Negative late fee", "Lendable from the group", group defaults).
- [ ] 2.2 Lending section in resource and group forms (override in resource form, hidden for members); verify with bUnit tests and the lending-ui scenario "Make a resource lendable".

## 3. Loans

- [ ] 3.1 Migration: `IsLoan`, `HandedOverAt/ById`, devices, `LateFee`, `LateFeeWaived`, `OverdueNoticeSentAt`, field phase `HandOver`; backup columns and upgrade step; verify with `BackupFormatTests` and full `dotnet test Slotter.Tests`.
- [ ] 3.2 Loan flag on booking creation, derived loan state, cancel only while reserved; verify with unit tests for state derivation and `BookingServiceTests`.
- [ ] 3.3 Free-text devices when booking and changed by staff, in history and confirmation email; verify with service tests ("Devices when booking", "Too many devices").
- [ ] 3.4 Hand-over with hand-over fields (permission, start day, required fields), history and event log; verify with `BookingServiceCompletionTests` ("Device handed over", "Hand-over before the start day").
- [ ] 3.5 Return: completion from hand-over on, early return frees the resource in conflict checks, feedback by user during a loan; verify with service tests ("Early return", "Return of a reserved loan", "Feedback during a loan").
- [ ] 3.6 Extension by the loan's user or staff, paid in the same transaction (wallet, budget, manual by staff) or rejected; verify with service tests ("Extension", "Extension into a booking", "Extension after the end", "Extension paid from the wallet", "Wallet too low for the extension", "Extension paid at the desk").
- [ ] 3.6a Loans without a resource: nullable `ResourceId`, `ManualPrice`, creation and extension by "Book for others", null-safe queries (lists, calendar, statistics, feed, backups); verify with service tests ("Loan of a device not in Slotter", "Free loan", "Without devices", "Extension with added amount") and full `dotnet test Slotter.Tests`.
- [ ] 3.7 Late fee on return (amount, factor, waive); verify with unit tests of the fee calculation and service tests of the four late fee scenarios.
- [ ] 3.8 Overdue email in `BookingReminderService` with email type and resx (en, de); verify with `BookingReminderServiceTests` ("Email at the end").

## 4. UI

- [ ] 4.1 Booking page: "Further devices" for lendable resources; hand-over fields not asked; verify with bUnit and the lending-ui scenario "Devices entered".
- [ ] 4.2 Details page: state, devices, hand-over, "Hand over", "Extend", "Return" dialogs with late fee; verify with bUnit and lending-ui scenarios.
- [ ] 4.2a Extend dialog with added amount and payment choice; `/loans/new` form; verify with bUnit and lending-ui scenarios ("Extension needs payment", "Create from the loans page", "New loan without permission").
- [ ] 4.3 Loan states in `/bookings` and all bookings; `/loans` page with navigation entry; resx (en, de); verify with bUnit and lending-ui scenarios ("Overdue in the list", "Loans of the day", "Without permission", "German loans page").

## 5. Acceptance tests and docs

- [ ] 5.1 Bind the steps of the new and changed scenarios and list them in `covered-scenarios.txt`; run only these scenarios locally.
- [ ] 5.2 Decision log entry (loan as booking, derived state); feature page "Lending" with screenshots, resources/bookings pages, README, `docs/index.md`, `docs/features/index.md`, privacy inventory (devices, hand-over answers); verify with strict docs build.

## Workflow follow-up

- Draft PR with screenshots, AI review, the person tries it, then `/openspec-archive-change` and ready.
