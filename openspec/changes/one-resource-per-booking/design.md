## Context

`Booking` has `Items` (`BookingItem`: resource id, resource name, price per hour, `Values`). Event bookings already have one item. The conflict check, rule check, price, calendar layout, emails and history iterate over items. Decision 023 introduced several resources per booking with an all-or-nothing save.

## Goals / Non-Goals

**Goals:** one resource per booking in data, services and UI; no data loss for existing bookings.

**Non-Goals:** a "book several resources at once" shortcut that creates several bookings in one step (can follow later as UI convenience); changing booking IDs of existing single-resource bookings.

## Decisions

- **Data model**: move the item fields onto `Booking` (`ResourceId` required FK, `ResourceName`, `PricePerHour`) and rename `BookingItemValue` to `BookingValue` with `BookingId`. Alternative: keep `BookingItem` with a unique index on `BookingId` → keeps the join and code paths for a 1:1 relation.
- **Migration**: EF Core operations add the columns, then SQL in the migration copies the first item per booking onto the booking and, for each further item, inserts a copy of the booking (with attributes, history entries and values) for that item. The rule "no handwritten SQL" in migrations is broken here because EF Core has no data-copy operation; the SQL stays in the migration and is covered by a migration test on a database seeded before the migration. Down migration: not supported (data split cannot be undone); throws.
- **Resource deletion**: `BookingDeletionParticipant`/resource service deletes bookings of the resource (cascade), sends cancellation for upcoming ones.
- **History**: the field "resources" becomes "resource"; old history entries keep their stored text.
- **Decision log**: new entry "One resource per booking" superseding the several-resources part of 023; conflict check under write lock and reminders stay.

## Risks / Trade-offs

- [Split bookings get new IDs; IDs on cost centre forms refer to the original] → the first resource keeps the original booking ID.
- [Several bookings no longer saved atomically] → accepted (issue #78); each booking is checked and saved under the write lock.
- [Large diff touching booking code paths] → acceptance and unit tests for bookings cover the behavior before and after.

## Migration Plan

Back up the database before updating (as for every update). The migration runs on start; no downgrade.
