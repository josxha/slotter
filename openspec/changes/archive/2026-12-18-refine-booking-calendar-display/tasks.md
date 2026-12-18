## 1. Time range

- [x] 1.1 `CalendarLayout.Range` extends only for bookings outside the opening-hours range; verified by unit tests in `CalendarLayoutTests` (booking beyond closing, booking outside, blocked time beyond, no opening hours)
- [x] 1.2 Lighter closed marking in `BookingCalendar.razor.css`; bind "Booking beyond closing", "Booking outside opening hours", "Blocked time beyond opening hours"; verified by the acceptance tests

## 2. Row labels

- [x] 2.1 Name only the top row "{name} ({n}×)" with n instances (one instance: "{name}"), free row without name and only if the rows with entries are fewer than the instances; verified by updated steps for the "Compact rows for instances" scenarios

## 3. Related entries and legend

- [x] 3.1 `data-key` on entries and highlight in the calendar JS module; bind "Booking over two days"; verified by the acceptance test
- [x] 3.2 `CalendarEntryKind.Event` with own style; `CalendarLayout.EntryKinds`; legend samples with resx keys (en, de); verified by unit tests and the "Legend …" scenarios

## 4. Resource filter

- [x] 4.1 `resource=` in the URL and the service filter (union with groups); verified by a service test and the "Filter by resource", "Group and resource together" scenarios
- [x] 4.2 Resource search with removable chips in the calendar page; "all labels are German" still passes

## 5. Docs

- [x] 5.1 Update `docs/features/` calendar page (filter, legend, highlight) and its screenshot; verified by `zensical build --strict`

## Workflow follow-up

- Human review, then `openspec archive refine-booking-calendar-display` and spec links in `docs/` to `openspec/specs/`.
