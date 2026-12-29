# Proposal

## Why

Lending devices is a common way to use resources, but Slotter models it with a workaround option ("on site" / "lending"). That cannot record a hand-over, an early return, an extension, a late fee or devices that are not set up as resources (issue #209).

## What Changes

- New: a resource (or its group) can be marked as lendable. Every booking of a lendable resource is a loan. Bookings of events are never loans.
- New: price unit "per week" for resources, groups and option values, so a loan can cost per hour, day or week.
- New: a loan goes through "reserved" → "lent" (handed over) → "returned" (completed); a lent loan past its end is "overdue".
- New: hand-over by staff with hand-over fields (new booking-field phase "hand-over", e.g. "Device complete and working").
- New: a loan lists further devices as free text (up to 20 lines), entered when booking and changed at hand-over.
- New: return is the existing completion with the feedback fields (user, staff, both or either). A lent loan can be returned before its end; the resource is free from the return on; the price stays (no partial refund).
- New: staff create a loan without a resource, only with free-text devices and an optional manual price (empty = free); no conflict or rule check.
- New: the loan's user or staff extend a loan before its end if the resource is free in the added time. The added time costs at the loan's prices (without a resource: an amount staff enter) and is paid when extending: wallet or budget, or a manual payment recorded by staff. Not paid, no extension.
- New: optional late fee per resource or group: a fixed amount per hour, day or week, or a factor of the loan price. It is added at return for the time after the end; staff can waive it.
- New: email "loan overdue" to the loan's user when a lent loan passes its end.
- New: page `/loans` for staff: loans to hand over today, lent and overdue loans; `/loans/new` for loans without a resource.
- Changed: "Complete bookings" also allows handing over loans.

Out of scope: partial refunds on early return, blocking later bookings while a loan is overdue, automatic conversion of existing "on site" / "lending" options.

Interplay with `require-payment-to-confirm` (pull request #226, open): a loan is confirmed like any booking. An extension is paid when saved, so it never leaves an amount open. A late fee leaves an amount open and does not make a confirmed loan awaiting again, as that change already states for later changes.

## Capabilities

### New Capabilities

- `lending`: lendable resources, loans without a resource, loan states, hand-over, free-text devices, early return, extension with payment, overdue, late fee, overdue email.
- `lending-ui`: lending settings in resource and group forms, loan actions on the booking details page, loan states in lists, the `/loans` and `/loans/new` pages.

### Modified Capabilities

- `resources`: price unit "per week"; lending settings as group default with override.
- `resource-groups`: lending settings as group default.
- `resource-options`: price unit "per week" for option values.
- `bookings`: price of a booking includes the price per week.
- `booking-fields`: phase "hand-over".
- `booking-completion`: permission covers hand-over; loans are completable from hand-over on.

## Impact

- Data: resources and groups get lending settings and late fee; bookings get an optional resource (loans without a resource), price per week, hand-over time/user, hand-over values, free-text devices, late fee; booking fields get the phase "hand-over". Migration: existing rows are not lendable, not loans, price per week 0.
- Services: booking service (hand-over, return, extend, late fee), price calculation, background job for overdue emails, backup format (new columns, next free format number).
- UI: resource/group/option forms, booking page and details page, bookings lists, new `/loans` page, navigation entry, resx strings (en, de), email type, event log types.
- Docs: new feature page "Lending", resources and bookings pages, README/index feature lists, privacy (free-text devices and hand-over values are booking content).
