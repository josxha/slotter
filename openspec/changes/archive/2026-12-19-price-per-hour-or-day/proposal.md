## Why

Resources and option values have only a price per hour. Resources lent by the day (e.g. a sewing machine taken home) need a price per day. A day price cannot be stored as an hourly price with 2 decimals (10.00 per day = 0.41666… per hour), so the unit has to be stored with the price. Part of #138 (price unit; slot length per option value stays open there).

## What Changes

- Resources and option values have a price unit "per hour" (default) or "per day". Existing prices keep their amount and become "per hour".
- A booking has a price per hour and a price per day: the base price (resource price or replacing value) and adding values each count towards their unit. Each sum is at least 0, so a discount only reduces prices of its own unit.
- Total = price per hour × hours + price per day × days (1 day = 24 hours), rounded to 2 decimals as today. Bookings keep a snapshot of both prices and of each value's price and unit.
- Prices are shown with their unit ("5.00 € / hour", "20.00 € / day"); totals stay without unit.
- Resource form and option form take the price as amount and unit in one field.
- The resource list sorts prices of both units by their hourly equivalent.
- Unchanged: payment status (total above 0), booking emails (total only), price checks (≥ 0, 2 decimals, discounts only for adding values).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resources`: "Resource data" (price unit); "Price per hour of a booking" renamed to "Prices per hour and per day of a booking" and changed.
- `resource-options`: "Option value data" (price unit), "Option pages" (unit in the form and list).
- `bookings`: "Price of a booking" (price per day, total formula, unit in the snapshot).
- `booking-ui`: "Live check and price", "Resource choice" (price with unit).
- `resource-management-ui`: "Resource list", "Sort and search the resource list"; new "Price with unit in the resource form".
- `app-layout`: new "Prices with unit".

## Impact

- Data model: price unit on resources and option values; price per day on bookings; price unit on booked values. One migration; existing data becomes "per hour" without changing any total.
- Price calculation, booking total and the payment filter query.
- Resource form, option form, resource list, option list, booking page, details page, booking lists.
- resx (en, de), `docs/features/` (resources, options, bookings), decision log.
