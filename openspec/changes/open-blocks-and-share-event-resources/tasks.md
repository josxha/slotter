## 1. Calendar: open blocks

- [x] 1.1 Add the block id to calendar entries of blocks without event; verify in `BookingCalendarServiceTests`.
- [x] 1.2 Link such blocks to `/blocks/{id}` with `returnUrl` for holders of "Manage blocks"; block form back button uses `returnUrl`; verify with acceptance scenarios "Block without permission" and "Open a block" and a `BlockedTimeEditPageTests` case for the back link.

## 2. Events: use and block the same resource

- [x] 2.1 Change the `EventResource` key to event, resource and mode, with a migration; verify with `EventServiceTests` saving both modes for one resource.
- [x] 2.2 Validate duplicates per mode and the instance sum (`InstancesExceedResource`, en/de message); verify in `EventServiceTests` for "Used and blocked instances exceed the resource" and "All instances used and some blocked".
- [x] 2.3 Check readers of event resources (event page, list, copy, history, bookings and block of the event) for one row per resource; verify with `EventPageTests`, `EventManageListTests` and copy tests.
- [x] 2.4 Event form: allow a resource in both selections, instances per selection; verify in `EventEditPageTests` and acceptance scenario "Resource in both selections".
- [x] 2.5 Bind the events scenarios ("Use one printer and block another", the two rejections) as service acceptance steps; update `covered-scenarios.txt`.

## 3. Docs

- [x] 3.1 `docs/features/booking-calendar.md`: managers open blocks from the calendar.
- [x] 3.2 `docs/features/events.md`: a resource can be used and blocked in parts.
