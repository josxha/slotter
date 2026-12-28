# Tasks

## 1. Model and permission

- [x] 1.1 Add `WalletTransaction` and the `Payment` columns `ManualAmount` and `Details` with an EF Core migration; verify with `dotnet test Slotter.Tests` (full run, model change)
- [x] 1.2 Add permission `ManageWallets`, category `Wallets` and resx keys (en, de); verify `RoleRulesTests` and the scenario "Permission offered"

## 2. Wallet domain and service

- [x] 2.1 Add `WalletRules` (amount paid from the wallet, kinds and signs) and `PaymentRules` (status, wallet and manual part, open amount); verify with `PaymentRulesTests`
- [x] 2.2 Add `WalletLedger` and `WalletService` (balance, transactions, credit, debit, event log entries, view rights) and verify with `WalletServiceTests`, incl. a concurrent-debit test
- [x] 2.3 Add `WalletDeletionParticipant` and the balance for the delete dialog; verify in `WalletServiceTests`

## 3. Paying and refunding

- [x] 3.1 Pay bookings via wallet (full or partial) on create, later from the details page and in the edit form; manual payment of the open amount with payment details; refund the wallet part on cancel (`WalletRefundInterceptor`) and the excess on a lower total; verify in `WalletServiceTests`, `BookingPaymentTests` and the `wallets` and `bookings` scenarios
- [x] 3.2 Pay registrations and waiting-list entries via wallet (full or partial); manual payment with details; refund on cancel, removal, event cancellation and waiting in vain; verify in `WalletServiceTests`
- [x] 3.3 Backup section `wallets` with dependencies and format version 18; verify in `BackupFormatTests`

## 4. UI

- [x] 4.1 "Manual" in "Payment" and the switch "Use wallet balance" (hidden with a budget) on the booking page, edit form and event page, "<x> from wallet, <y> to pay"; verify with bUnit in `WalletPagesTests`
- [x] 4.2 "Pay from wallet", payment lines, "Mark as paid" with "Payment details" and "Refund to wallet" on booking details and event page/participant list; open amount in lists, filter "paid from the wallet"; verify with bUnit in `WalletPagesTests`
- [x] 4.3 Pages `/wallet`, `/wallets`, `/wallets/{userId}` and nav entries; verify with bUnit in `WalletPagesTests`
- [x] 4.4 Wallet balance in the delete dialog

## 5. Acceptance tests and docs

- [x] 5.1 Bind the new `wallets`, `bookings` and `event-registration` scenarios and list them in `covered-scenarios.txt`; run only these locally
- [x] 5.2 Add `docs/features/wallets.md`, update README feature list, `docs/index.md` cards, `docs/features/index.md`, budgets page ("Manual"), privacy data inventory (transactions) and the decision log; verify with the strict docs build
