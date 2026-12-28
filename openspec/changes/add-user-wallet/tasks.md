# Tasks

## 1. Model and permission

- [ ] 1.1 Add `WalletTransaction`, `Payment.Source` and `PaymentStatus.Refunded` with an EF Core migration (existing rows: `Source = Budget` where `BudgetId` is set, else `Manual`); verify with `dotnet test Slotter.Tests` (full run, model change)
- [ ] 1.2 Add permission `ManageWallets`, category `Wallets` and resx keys (en, de); verify `PermissionsTests` and the scenario "Permission offered"

## 2. Wallet domain and service

- [ ] 2.1 Add `WalletRules` (balance, check, kinds and signs) and verify with `WalletRulesTests`
- [ ] 2.2 Add `WalletService` (balance, transactions, credit, debit, pay, refund, refund of items paid by hand, event log entries, view rights) and verify with `WalletServiceTests`, incl. a concurrent-payment test
- [ ] 2.3 Add `WalletDeletionParticipant` and the balance for the delete dialog; verify in `WalletServiceTests`

## 3. Paying and refunding

- [ ] 3.1 Pay bookings via wallet on create, later from the details page and on staff change (difference, "Pay later" refunds); refund on cancel; refuse manual marks; verify in `WalletServiceTests` and the `wallets` and `bookings` scenarios
- [ ] 3.2 Pay registrations and waiting-list entries via wallet; refund on cancel, removal, event cancellation, automatic cancellation and waiting in vain; verify in `WalletServiceTests`
- [ ] 3.3 Backup section `wallets` with dependencies and new format version; verify in `BackupServiceTests` and the scenario "Wallets section"

## 4. UI

- [ ] 4.1 "Wallet" and "Pay later" in "Payment" on the booking page, edit form and event page, "only <amount> left"; verify with bUnit in `WalletPagesTests`
- [ ] 4.2 "Pay from wallet" and "Refund to wallet" on booking details and event page/participant list, "paid via wallet"/"refunded to wallet" in lists, filter "paid via wallet"; verify with bUnit in `WalletPagesTests`
- [ ] 4.3 Pages `/wallet`, `/wallets`, `/wallets/{userId}` and nav entries; verify with bUnit in `WalletPagesTests`
- [ ] 4.4 Wallet balance in the delete dialog; verify with bUnit in the user management page tests

## 5. Acceptance tests and docs

- [ ] 5.1 Bind the new and changed scenarios and list them in `covered-scenarios.txt`; run only these locally
- [ ] 5.2 Add `docs/features/wallets.md`, update README feature list, `docs/index.md` cards, `docs/features/index.md`, budgets page ("Pay later"), privacy data inventory (transactions) and the decision log; verify with the strict docs build
