## 1. Data

- [x] 1.1 `ScheduleColor` and `OpeningHoursSchedule.Color`, migration `AddScheduleColor`; saved by `OpeningHoursService`

## 2. Management UI

- [x] 2.1 Colour field in the schedule form, swatch in the list, copied with the schedule; verified by `ScheduleFormTests.Copy_of_a_schedule_is_unsaved_with_new_name_and_same_hours`

## 3. Calendar

- [x] 3.1 Highlights per resource from its coloured schedules, clipped to the shown range; verified by `BookingCalendarServiceTests.Coloured_schedules_are_highlighted_for_every_viewer` and `CalendarLayoutTests.Highlights_are_clipped_to_the_shown_range`
- [x] 3.2 Bands and legend in the calendar; verified manually in the browser

## 4. Docs

- [x] 4.1 `docs/features/opening-hours.md` and `docs/features/booking-calendar.md` show the colours
