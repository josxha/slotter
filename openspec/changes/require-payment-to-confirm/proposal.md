# Proposal

## Why

A booking or event registration with a price is valid as soon as it is saved, paid or not. Staff then chase open payments, and users who never pay still block resources and places. A booking or registration should only be valid once it is paid. This also prepares online payment (issue #65): a payment provider then only needs to record a payment within the deadline.

## What Changes

- New: a booking or registration with an amount above 0 is "awaiting payment" after saving and becomes "confirmed" once its payments cover the amount. Budget charges and the wallet pay when saving, so these are confirmed at once. Amounts of 0 are confirmed at once.
- New: an awaiting booking or registration holds its resource instance or place, so a second user cannot take it while the first one pays. Whoever saves first holds it.
- New: a payment deadline, configured per instance (`Payments:Deadline`, default 24 hours after saving, never later than the start). Not paid by then, the booking or registration is cancelled by the system with "not paid in time", wallet payments are refunded and the user gets an email.
- New: emails state the open amount and the deadline while awaiting payment; a second email confirms once paid.
- Manual payments (recorded by staff with "Payment details", e.g. a payment reference) confirm like any other payment. Online providers can later record a payment with their payment ID.
- A registration that expires frees its place like a cancellation, so users on the waiting list are told about it (see change `notify-on-free-places`).
- Confirmed stays confirmed: a later change that leaves an amount open (see wallets, "Changing a paid booking") does not make it awaiting again.
- **BREAKING**: paid bookings and registrations without budget or wallet are no longer valid until staff record the payment. Existing bookings and registrations stay confirmed.

Out of scope: online payment providers (#65), changing the deadline per resource or event, extending a deadline by hand.

Builds on `add-user-wallet` (pull request #222), which must be merged first.

## Capabilities

### New Capabilities

- `payment-confirmation`: awaiting payment and confirmed, holding places, payment deadline, expiry, payment emails.

### Modified Capabilities

- `event-registration-ui`: awaiting payment with deadline on the event page and in the participant list.
- `booking-ui`: awaiting payment with deadline after saving, on the details page and in the lists.

## Impact

- Bookings and registrations get a confirmation time and a payment deadline (migration: existing rows confirmed at their creation).
- Booking, registration and wallet services set the state in their saving transaction; a background job cancels expired ones.
- New configuration `Payments:Deadline`, email types, resx strings (en, de), event log entries, backup columns.
- Docs: booking, event and wallet feature pages, configuration table, privacy unchanged (no new personal data).
