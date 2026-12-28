# Proposal

## Why

The waiting list registers the first waiting user automatically when a place becomes free. For paid events this means users either pay when joining (and get refunds when they wait in vain) or get a place they have not paid for. A list of users who want to be told about free places avoids both: whoever registers first after the notice gets the place, with the normal registration and payment.

## What Changes

- **BREAKING**: the waiting list no longer has an order, positions or automatic registration. It becomes a list of users who are notified when a place becomes free ("Notify me when a place becomes free").
- Joining stores only the user and the language; no registration questions, no payment, no budget reservation.
- When a place becomes free before the start, for any reason, every user on the list gets one email within a minute with a link to the event page. They register as usual; whoever is saved first gets the place. The others stay on the list.
- Registering for the event ends the user's entry. Entries still end at the start, when registration is turned off, when the event is cancelled and when staff remove them.
- Removed: budget reservations for waiting-list entries and paying from the wallet when joining.
- Existing entries stay on the list; their budget reservations are released and wallet payments refunded.

## Capabilities

### New Capabilities

_None._

### Modified Capabilities

- `event-waiting-list`: no order or promotion; notification of free places; joining without questions; emails and event log adjusted.
- `event-registration-ui`: event page offers "Notify me when a place becomes free" without questions or payment; no positions; payment choice only when registering.
- `budgets`: no waiting-list reservations, no reserved amount.
- `budgets-ui`: no reserved amount or reserved entries on the budget page.
- `wallets`: joining a waiting list no longer pays from the wallet.

## Impact

- Builds on `add-user-wallet` (pull request #222), which must be merged first. Independent of `require-payment-to-confirm`.
- `WaitingListService`, `EventRegistrationService`, budget and wallet code: promotion and reservations removed, notification added. Migration releases reservations and refunds wallet payments of waiting entries.
- New email type for free places; joining email without position; promotion email removed. resx strings (en, de), event types.
- Docs: events feature page, budgets and wallets pages.
