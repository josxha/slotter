## Context

`Booking` has `Items` (`BookingItem`: resource id, resource name, price per hour, `Values`). Event bookings already have one item. The conflict check, rule check, price, calendar layout, emails and history iterate over items. Decision 023 introduced several resources per booking with an all-or-nothing save.

## Goals / Non-Goals

**Goals:** one resource per booking in data, services and UI; no leftovers of the old model in specs, code, tests and docs.

**Non-Goals:** a "book several resources at once" shortcut that creates several bookings in one step (can follow later as UI convenience); changing booking IDs of existing single-resource bookings.

## Decisions

- **Data model**: move the item fields onto `Booking` (`ResourceId` required FK, `ResourceName`, `PricePerHour`) and rename `BookingItemValue` to `BookingValue` with `BookingId`. Alternative: keep `BookingItem` with a unique index on `BookingId` → keeps the join and code paths for a 1:1 relation.
- **Migration**: no data migration. Bookings with more than one item are deleted (cascade: attributes, history, values); for the rest, the item's resource, name, price and values move onto the booking. Deleting and copying the single item needs two short SQL statements in the migration, because EF Core has no data-copy operation. Down migration: not supported; throws. Alternative: split into one booking per resource → more code and a migration test for data the maintainer does not need to keep.
- **Cleanup**: code paths, tests and acceptance steps for several resources per booking (combined slot grid, longest deadline, all-or-nothing save, partial deletion) are removed, not kept behind checks. Scenarios that only made sense with several resources are removed or rewritten.
- **Resource deletion**: `BookingDeletionParticipant`/resource service deletes bookings of the resource (cascade), sends cancellation for upcoming ones.
- **History**: the field "resources" becomes "resource"; old history entries keep their stored text.
- **Decision log**: new entry "One resource per booking" superseding the several-resources part of 023; conflict check under write lock and reminders stay.

## Risks / Trade-offs

- [Bookings with several resources are lost] → accepted by the maintainer as a one-time exception for this change; other schema changes migrate existing data. The release notes say so.
- [Several bookings no longer saved atomically] → accepted (issue #78); each booking is checked and saved under the write lock.
- [Large diff touching booking code paths] → acceptance and unit tests for bookings cover the behavior before and after.

## Migration Plan

Back up the database before updating (as for every update). The migration runs on start and deletes bookings with several resources; no downgrade.
