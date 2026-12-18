## Context

- `Resource.PricePerHour` and `ResourceOptionValue.PricePerHour` (`decimal(9,2)`), value `PriceMode` (Adds, Replaces).
- `PriceCalculator.PerHour` returns one combined rate, at least 0. `Booking.PricePerHour` stores it; `BookingValue` stores each value's `PricePerHour` and `PriceMode`.
- `Booking.Total` = `BookingPrice.For(rate, start, end)`: rate × minutes ÷ 60, rounded to 2 decimals, `MidpointRounding.AwayFromZero`.
- The payment filter of "All bookings" repeats the total check in SQL (`PricePerHour × minutes ≥ 0.3`).
- PR 115 (`improve-resource-form`, open) adds the `DurationField` component (number and unit select in one field) and slot lengths up to 1 day.

## Goals / Non-Goals

**Goals:**
- Price unit per resource and per option value; exact totals for day prices.
- No change to existing totals.

**Non-Goals:**
- Slot length or minimum duration per option value (rest of #138).
- Calendar days or started days as the day unit (see Open questions).
- Units other than hour and day.

## Decisions

- **Storage of prices**: `Resource` and `ResourceOptionValue` get `Price` (renamed from `PricePerHour`, same precision) and `PriceUnit` (enum `Hour`, `Day`; stored as string like `PriceMode`, default `Hour`).
  - Why not convert to an hourly price: 10.00 per day is 0.41666… per hour; with 2 decimals the total of a day is 9.84, and the form could not show 10.00 again.
- **Rates of a booking**: `PriceCalculator.Rates(resource, values)` returns `(PerHour, PerDay)`. The base price (replacing value or resource) and each adding value go to the sum of their unit; each sum is clamped at 0. For prices with one unit this equals today's `PerHour`.
  - Why clamp per unit: a combined clamp on the total would show negative rates ("5.00 € / hour − 10.00 € / day") and needs the interval to compute the rate. A discount in another unit than the base price is rare; it is ignored where its unit has no price.
- **Booking snapshot**: `Booking` keeps `PricePerHour` and gets `PricePerDay` (`decimal(9,2)`, default 0). `BookingValue.PricePerHour` becomes `Price` plus `PriceUnit`. Both sums keep 2 decimals because every price has 2 decimals.
  - Why two amounts and not one price with a unit: a booking can combine units (day resource, hourly material).
- **Total**: `BookingPrice.For(perHour, perDay, start, end)` = round(perHour × minutes ÷ 60 + perDay × minutes ÷ 1440, 2, AwayFromZero). One rounding at the end, as today. Minutes are the wall-clock difference used today; a DST day counts as 24 hours.
- **Payment filter**: SQL condition becomes `(PricePerHour × 24 + PricePerDay) × minutes ≥ 7.2` (total ≥ 0.005 × 1440), with the existing floating-point margin. `PaymentQueries` and the total share one helper so they stay equal; covered by a test with a day price of a short booking.
- **Migration** `PriceUnit`: rename the price columns of resources, option values and booking values; add `PriceUnit` with default `'Hour'` to the three tables; add `Bookings.PricePerDay` with default 0. Existing rows keep their amounts, so every stored total stays the same. Down migration renames back and drops the new columns; day prices would then count as hourly prices, so it is not supported (as in `OneResourcePerBooking`). Covered by a migration test.
- **Display**: one helper `PriceFormat` (amount via `CurrencyFormat` plus resx `PriceUnit_Hour_Suffix` "/ hour", `PriceUnit_Day_Suffix` "/ day"; de "/ Stunde", "/ Tag") used by resource list, option list, option value labels ("PLA (+0.50 € / hour)" instead of "/h"), resource chips and resource choice on the booking page, `BookingPriceTable`, details page and history lines. A booking with both rates shows "0.50 € / hour + 20.00 € / day". The column header "Price per hour" becomes "Price".
- **Form input**: one `PriceField` component on the pattern of `DurationField` from PR 115: number input and unit select inside one field on `MudInputControl`; the label is linked to the number input, the unit select has only `aria-label` "Unit"; helper and error text span the whole field. Used in the resource form and for each value in the option form. Validation stays in `ResourceRules`/`CatalogRules` on the amount.
  - Depends on PR 115: merge it first and reuse its layout and CSS. If PR 115 is not merged, this change adds the shared input control itself and PR 115 rebases on it.
- **Sort by price**: the resource list sorts by `Price` for hours and `Price ÷ 24` for days.
- **Copy**: resource and option copy include the unit (`CopyAsNew`).

## Risks / Trade-offs

- [Spec overlap with PR 115: both change resources and resource-management-ui, different requirements] → archive PR 115 first; this change rebases its deltas on the archived specs.
- [Day = 24 hours: a room booked 09:00–17:00 at 100.00 per day costs 33.33] → stated in the docs; calendar days are an open question.
- [Discounts in another unit are ignored] → stated in the option docs and covered by the scenario "Discount only reduces its unit".

## Open Questions

- Day unit: 24 hours (proposed, matches day slots from PR 115), each started calendar day, or each started 24 hours?
- Discount in another unit than the base price: ignore (proposed), or clamp only the total?
