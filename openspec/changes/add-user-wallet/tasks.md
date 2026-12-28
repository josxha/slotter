# Tasks

## 1. Model and permission

- [ ] 1.1 Add `WalletTransaction` and change `Payment` to amounts (`Source`, `Amount`, `Details`) with an EF Core migration that converts the newest status row per item; verify with `dotnet test Slotter.Tests` (full run, model change) and a migration test for the conversion
- [ ] 1.2 Add permission `ManageWallets`, category `Wallets` and resx keys (en, de); verify `PermissionsTests` and the scenario "Permission offered"

## 2. Wallet domain and service

- [ ] 2.1 Add `WalletRules` (balance, amount paid from the wallet, kinds and signs) and payment status by paid amount (paid, not paid with open amount); verify with `WalletRulesTests` and `PaymentQueriesTests`
- [ ] 2.2 Add `WalletService` (balance, transactions, credit, debit, pay, refund, refund of items paid by hand, event log entries, view rights) and verify with `WalletServiceTests`, incl. a concurrent-payment test
- [ ] 2.3 Add `WalletDeletionParticipant` and the balance for the delete dialog; verify in `WalletServiceTests`

## 3. Paying and refunding

- [ ] 3.1 Pay bookings via wallet (full or partial) on create, later from the details page and in the edit form; manual payment of the open amount with payment details; refund the wallet part on cancel and the excess on a lower total; verify in `WalletServiceTests`, `BookingServiceTests` and the `wallets` and `bookings` scenarios
- [ ] 3.2 Pay registrations and waiting-list entries via wallet (full or partial); manual payment with details; refund on cancel, removal, event cancellation, automatic cancellation and waiting in vain; verify in `WalletServiceTests`
- [ ] 3.3 Backup section `wallets` with dependencies and new format version; verify in `BackupServiceTests` and the scenario "Wallets section"

## 4. UI

- [ ] 4.1 "Manual" in "Payment" and the switch "Use wallet balance" (hidden with a budget) on the booking page, edit form and event page, "<x> from wallet, <y> to pay"; verify with bUnit in `WalletPagesTests`
- [ ] 4.2 "Pay from wallet", payment list, "Mark as paid" with "Payment details" and "Refund to wallet" on booking details and event page/participant list; open amount and "refunded to wallet" in lists, filter "paid from the wallet"; verify with bUnit in `WalletPagesTests`
- [ ] 4.3 Pages `/wallet`, `/wallets`, `/wallets/{userId}` and nav entries; verify with bUnit in `WalletPagesTests`
- [ ] 4.4 Wallet balance in the delete dialog; verify with bUnit in the user management page tests

## 5. Acceptance tests and docs

- [ ] 5.1 Bind the new and changed scenarios and list them in `covered-scenarios.txt`; run only these locally
- [ ] 5.2 Add `docs/features/wallets.md`, update README feature list, `docs/index.md` cards, `docs/features/index.md`, budgets page ("Manual"), privacy data inventory (transactions) and the decision log; verify with the strict docs build
