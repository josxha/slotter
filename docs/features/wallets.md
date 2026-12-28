# Wallets

Every user has a wallet: a balance in the instance's currency that pays bookings and event registrations and receives refunds. The balance never goes below 0. The own wallet is under **Wallet** once it has a transaction.

![Wallet page with balance and transactions](../images/screenshots/wallet.png){ .screenshot }

## Paying with the wallet

When a booking or a registration costs something and the user has a balance, the form offers **Use wallet balance**. It is off by default. The wallet pays the open amount, or its whole balance if that is lower; the form shows how much comes from the wallet and how much is left to pay. The rest is paid in another way, e.g. at the desk. A budget pays the whole amount, so the switch is hidden when a budget is chosen.

A booking or registration that is not paid yet can be paid from the wallet later, from its details page or the event page, until its payment deadline. Paying the rest confirms it. The waiting list takes no payment.

## Manual payments

"Manual" covers every payment that Slotter does not track, e.g. cash or card at the desk. Staff mark the open amount as paid and can add payment details such as a receipt number. A booking or registration shows what came from the wallet and what was paid manually.

## Refunds

When a booking or registration is cancelled, the part paid from the wallet goes back to the wallet. This also applies when an event is cancelled or a booking or registration expires unpaid. When a booking gets cheaper, the difference goes to the wallet.

Manual payments of a cancelled booking or registration can be refunded to the wallet once by staff with "Manage wallets", e.g. instead of paying cash back.

## Managing wallets

Users with "Manage wallets" find all wallets under **Wallets**, credit amounts (e.g. a top-up paid at the desk) and debit them (e.g. a payout), each with a reason. Every transaction is recorded in the event log. When an account is deleted, its wallet is deleted too; the delete dialog shows the balance that will be lost.

## Rules

[Wallets spec](https://github.com/josxha/slotter/blob/main/openspec/specs/wallets/spec.md), [wallet pages spec](https://github.com/josxha/slotter/blob/main/openspec/specs/wallets-ui/spec.md).
