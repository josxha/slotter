## 1. Domain

- [x] 1.1 `SlotItem` and `FreeStarts` over candidates, grid and minimum per item (verified by `BookingSlotsTests`: any of two printers, one booked; mixed with a single resource; candidate with longer minimum)
- [x] 1.2 `GetFreeStartsAsync` with items, `GetFreeResourcesAsync` (verified by `BookingServiceTests`: candidates without access excluded, free resources at a start agree with `CheckAsync`)

## 2. UI

- [x] 2.1 "Any of <group>" chip with mutual exclusion against single resources of the group in `BookingSelection` (verified by `BookingSelectionTests` and manually with Playwright)
- [x] 2.2 Resource choice step with preselection and price, then options and details for the chosen resource; no free resource left returns to the start times (verified by `BookingSelectionTests` and manually with Playwright, en and de)
- [x] 2.3 resx en/de

## 3. Docs

- [x] 3.1 `docs/user-guide/bookings.md`: "Any of <group>" and resource choice (verified by `zensical build --strict`)
