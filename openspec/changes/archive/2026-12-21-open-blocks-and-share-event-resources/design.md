## Context

Calendar entries link to bookings and events (`BookingCalendar.Link`). Blocks render without a link. `CalendarEntry` carries booking and event ids but no block id.

`EventResource` has the key (event, resource) and one `Mode`. `EventService.Validate` rejects a resource listed twice (`ResourceTwice`). Bookings of used resources and the block of blocked resources are created from the event's resources per mode.

## Goals / Non-Goals

**Goals:**

- Open blocks from the calendar for holders of "Manage blocks".
- Allow one event to use and block instances of the same resource.

**Non-Goals:**

- Opening blocks of events in the block form (they change only through the event).
- More than one entry per resource and mode.

## Decisions

- **Block id on calendar entries.** `CalendarEntry` gets `BlockId` for blocks that belong to no event. The page links it only if the viewer holds "Manage blocks", decided once per load like "View bookings". The link carries the calendar view as `returnUrl`, so the block form's back button returns to the calendar.
- **Key (event, resource, mode).** The simplest model for "at most one entry per resource and mode". Migration: change the primary key; rows stay as they are. Alternative (a second instance column for blocked instances) rejected: it mixes two meanings in one row and needs every reader to change.
- **Instance rule.** Per entry 1–99 or all, at most the resource's instances (unchanged). A resource in both modes needs numbers in both, and their sum is at most its instances. New problem code `InstancesExceedResource` with message "{resource}: used and blocked instances together exceed its {n} instances." Duplicate check becomes per resource and mode.
- **Form.** The option lists no longer hide resources selected in the other mode. Instances stay below each selection and are kept per mode.

## Risks / Trade-offs

- [Readers that assume one row per resource] → Search usages of `EventResources` (list, copy, event page, history) and group by mode where needed; covered by unit tests of copy and history.
