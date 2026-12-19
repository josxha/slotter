## 1. Prices and calculation

- [x] 1.1 `PriceUnit` enum; `Price` and `PriceUnit` on `Resource` and `ResourceOptionValue`; copy includes the unit; verified by `ResourceRulesTests`, `CatalogRulesTests` and `CopyAsNewTests`
- [x] 1.2 `PriceCalculator.Rates` (per hour, per day, clamped per unit); verified by `PriceCalculatorTests` with mixed units, replacing value with another unit and discounts of both units
- [x] 1.3 `BookingPrice.For(perHour, perDay, start, end)`; verified by unit tests for 36 hours at 20.00 per day (30.00), 12 hours with 0.50 per hour and 20.00 per day (16.00), and rounding at 0.005
- [x] 1.4 Booking snapshot: `Booking.PricePerDay`, `BookingValue.Price` and `PriceUnit`; set on create and change; verified by `BookingServiceTests` (create, change recomputes, later price change keeps the snapshot)
- [x] 1.5 Payment filter of "All bookings" uses both rates; verified by a `BookingServiceTests` case with a short booking at a day price
- [x] 1.6 Migration `PriceUnit` (rename columns, add units with default `Hour`, add `PricePerDay` with default 0); verified by a migration test that existing prices become per hour and totals stay the same

## 2. UI

- [x] 2.1 `PriceFormat` helper and resx (en, de) for "/ hour", "/ day", "per hour", "per day"; verified by `PriceFormatTests` (single unit, both units, both 0, German)
- [x] 2.2 `PriceField` (amount and unit in one field; shares `UnitField` with `DurationField`) in the resource form and for option values in the option form; verified by `ResourceEditPageTests` and an option form bUnit test (enter, show, default "per hour")
- [x] 2.3 Prices with unit in resource list (sort by hourly equivalent), option list, option value labels, booking page (resource chips, resource choice, details step) and details page; verified by bUnit tests of these pages
- [x] 2.4 Screenshots for the pull request: resource form with a day price, resource list, details step with a day price (before and after)

## 3. Acceptance tests

- [x] 3.1 Extend the price steps (`ResourcesSteps`, `BookingsSteps`, `ResourceOptionsSteps`): parse an optional "per hour"/"per day" after amounts; add "the price per day … is requested", "has the price … per day", "books it for N hours", "the booking shows … per hour, … per day and … in total"; reuse existing wording elsewhere
- [x] 3.2 Bind the UI steps (`ResourceSteps`, `BookingUiSteps`, app-layout steps): "the price of … reads …", "the price shows … per day", "the details step shows the price/total …", sort by price, option list
- [x] 3.3 Add every new scenario of this change to `covered-scenarios.txt`; run the changed features locally (`resources`, `resource-options`, `bookings`, `booking-ui`, `resource-management-ui`, `app-layout`)

## 4. Docs

- [x] 4.1 `docs/features/resources.md`, `resource-options.md`, `bookings.md`: price with unit, day = 24 hours, discount per unit; spec links to `openspec/changes/price-per-hour-or-day/specs/`
- [x] 4.2 `docs/features/index.md`, `README.md`, `docs/index.md` cards: mention prices per hour or per day; replace `docs/images/screenshots/resources.png` and `options.png` if they change visibly
- [x] 4.3 Decision log entry: price unit stored with the price, booking rates per unit, clamping per unit
- [x] 4.4 `dotnet test Slotter.Tests` and `openspec validate --all --strict` pass

## Workflow follow-up

- Human review of the proposal, then implementation in this pull request.
- After approval of the implementation: `openspec archive price-per-hour-or-day` in a separate commit and spec links in `docs/` to `openspec/specs/`. If PR 115 is archived first, rebase the deltas of `resources` and `resource-management-ui` on the archived specs.
