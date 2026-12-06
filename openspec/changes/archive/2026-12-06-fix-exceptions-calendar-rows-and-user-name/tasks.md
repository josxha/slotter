# Tasks

## 1. Opening hours exceptions

- [x] 1.1 Allow open exceptions with disjoint windows on the same date; unite their windows. Verify: `ScheduleValidatorTests.Open_exceptions_on_the_same_date_*`, `Closed_exception_and_open_exception_on_the_same_date_rejected`, `OpeningHoursCalculatorTests.Open_exceptions_on_the_same_date_add_up`, `Touching_exceptions_merge`, `Single_day_inside_a_range_adds_its_windows`.
- [x] 1.2 Require the reason in the exception dialog. Verify: `ScheduleFormTests.Exception_needs_a_reason`; manual check of the dialog.

## 2. Calendar rows

- [x] 2.1 Cap rows added by blocked instances at the number of instances. Verify: `CalendarLayoutTests.Kept_booking_over_a_block_shares_a_row_with_a_blocked_instance`, `Partial_block_uses_free_rows_before_sharing`, `One_instance_with_kept_booking_over_a_block_has_one_row`, `Blocked_bars_spread_over_rows_with_kept_bookings`.

## 3. App bar and pickers

- [x] 3.1 Show the display name in the user menu. Verify: `DisplayNameClaimTests`.
- [x] 3.2 Keep picker popovers at their own width. Verify: manual check of the event form.

## 4. Docs

- [x] 4.1 Update `docs/features/opening-hours.md` (exceptions on the same date) and `docs/features/booking-calendar.md` (rows with blocked times).
