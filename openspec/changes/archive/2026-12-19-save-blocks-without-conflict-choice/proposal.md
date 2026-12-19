## Why

Saving a block that conflicts with bookings first asks keep or cancel for every booking, and aborting saves nothing (#136). Staff who need to block a broken machine at once must decide on bookings before they know enough, for example before contacting the affected users.

## What Changes

- **BREAKING**: saving a block no longer asks about conflicting bookings. The block is saved at once and every conflicting booking is kept.
- The block's page `/blocks/{id}` lists the bookings that currently conflict with the block, with user, resources and interval. Each offers "Cancel booking" with confirmation. Cancelling works like the cancellation in the dialog today (any deadline, history, event, email with period and reason of the block).
- The list shows all bookings that currently conflict with the block, not only those that conflict because of the last save. A booking that conflicts with two blocks is listed on both.
- After saving a block with conflicting bookings, its page opens with a message naming the number of conflicts. Without conflicts the block list opens, as today.
- Events keep the conflict dialog. Their requirements no longer refer to blocks for it and state the rules themselves.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `blocks`: conflicting bookings are determined, not decided on save; "Cancel conflicting bookings" is replaced by "Cancel a conflicting booking" (an action on the block); "Only new conflicts are listed" is removed; "Kept bookings remain valid" is renamed "Conflicting bookings remain valid" (same rule).
- `block-management-ui`: the conflict dialog is replaced by the list of conflicting bookings on the block's page and the page shown after saving.
- `app-layout`: "Return to the list after saving" excepts blocks with conflicting bookings.
- `booking-emails`: the scenario for a cancellation caused by a block no longer saves the block in the same step.
- `events`: the conflict handling of events is described without referring to blocks, split into "Conflicting bookings of an event" and the new "Cancel conflicting bookings of an event"; rules unchanged.
- `event-management-ui`: the event conflict dialog is described without referring to blocks; rules unchanged.

## Impact

- `BlockedTimeService`: save without the cancel choice; new queries for the conflicts of one block and for cancelling one conflicting booking.
- `BlockedTimeEdit.razor`: conflict list below the form; navigation after save. `BookingConflictPanel` stays for events.
- Acceptance tests: rebind changed block scenarios, add the new ones, update `covered-scenarios.txt`.
- Docs: `docs/features/blocks.md` section on conflicting bookings.
- No schema change: whether a booking conflicts is computed, not stored.
