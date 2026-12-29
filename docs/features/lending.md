# Lending

A resource can be marked as lendable, e.g. a camera or a projector that users take home. Every booking of a lendable resource is a loan. Staff hand it over, users may extend it while they have it, and staff take it back. Lending is set on a [resource group](resource-groups.md) and can be overridden per [resource](resources.md).

![Loan with devices, hand-over and the actions Extend and Return](../images/screenshots/loan.png){ .screenshot }

## Booking a loan

Users book a lendable resource like any other resource. Prices can be set per hour, per day or per week. The booking page asks for **further devices** as free text, one per line, for things that are not resources in Slotter, e.g. a tripod or a memory card.

## States

A loan is **reserved** until it is handed over, then **lent**, and **overdue** once its end has passed. It ends as **returned** or **cancelled**. A reserved loan that was never handed over shows **not picked up** after its end. Lists of bookings show the state of each loan.

A reserved loan can be cancelled like a booking. Once handed over, it can no longer be cancelled.

## Hand-over

Users with "Complete bookings" hand a loan over from its start day on. [Booking fields](booking-fields.md) of the phase "hand-over" are filled in by staff at that moment, e.g. "Device complete and working". Staff can change the further devices at hand-over or later.

## Extending

Before its end, the user or staff can extend a loan if the resource is free for the added time. The added amount is paid when extending: from the wallet, from the budget the loan is charged to, or, by staff, as a manual payment with optional payment details. Without payment the extension is not saved.

## Return and late fee

Taking a loan back completes it. An early return frees the resource for the rest of the time; the price stays the same.

A late fee is optional: a fixed amount per hour, day or week, or a factor of the loan price for the overdue time. Staff see the fee when taking the loan back and can waive it. When a loan becomes overdue, its user gets the email "loan overdue".

## Loans page

**Loans** lists the loans to hand over today and the loans that are out, overdue first. Users with "Book for others" also create **loans without a resource** there, for devices that are not in Slotter. Such a loan has a user, a period, at least one device and an optional price; without a price it is free.

![Loans page with overdue, lent and reserved loans](../images/screenshots/loans.png){ .screenshot }

## Rules

[Lending spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-lending/specs/lending/spec.md), [lending pages spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-lending/specs/lending-ui/spec.md).
