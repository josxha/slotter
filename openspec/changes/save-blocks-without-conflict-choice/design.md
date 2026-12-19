## Context

`BlockedTimeService.SaveAsync` computes the bookings that conflict because of the save (`ConflictsAsync`: conflicts with the new version minus those without it and those with the stored version) and returns them instead of saving until the caller passes a keep/cancel choice for exactly that set. `BlockedTimeEdit.razor` shows `BookingConflictPanel` and then navigates to `/blocks`. `EventEdit.razor` uses the same panel and stays unchanged.

## Goals / Non-Goals

**Goals:**
- Save a block in one step, regardless of bookings.
- Show and cancel the conflicting bookings of a block on its page at any time.

**Non-Goals:**
- Events: keep their dialog.
- Marking blocks with conflicts in the block list, notifying users of a conflicting booking.
- Storing a "kept" decision per booking.

## Decisions

- **Conflicts are computed on read.** A booking conflicts with block B if it is not cancelled, has not ended, shares a resource with B and at some moment while B is active the blocked instances of all blocks plus the overlapping bookings exceed the instances. This is `ConflictingAsync` with B's stored interval, without the subtraction of older conflicts. Alternative: store the conflict set on save. Rejected: it goes stale when bookings, other blocks or resources change, and "no longer conflicts" would need its own updates.
- **All current conflicts, not only new ones.** "Only new conflicts" depends on the moment of saving and cannot be reproduced when the page is opened later. Staff need the full list to work through it.
- **Cancel one booking per action.** `CancelConflictingAsync(actor, blockId, bookingId)` checks in one transaction under the write lock that the booking still conflicts with the block, then cancels it through `BookingService.CancelForBlockedTimeAsync` and sends the email through `NotifyBlockedTimeCancellationsAsync` with the block as cause. If it no longer conflicts, it returns a problem and the page reloads the list. Replaces the set comparison and "list changed" retry.
- **Navigation after save.** `SaveAsync` returns the number of conflicts of the saved block; `GetConflictsAsync` lists them for the page. With conflicts the page navigates to `/blocks/{id}` and shows "Block saved. {n} bookings conflict with it." (singular text for one); otherwise it navigates to `/blocks` as today.
- **Event dialog unchanged.** `EventService` keeps its own conflict and cancel flow; `BookingConflictPanel` remains used only by events. The event specs are rewritten to state the rules they took from blocks.

## Risks / Trade-offs

- Conflicts are no longer brought to the user's attention when leaving the page without conflicts open → the success message names the number and the page shows the list; a marker in the block list can follow if needed.
- Computing conflicts on every page load costs a query per resource of the block → blocks have few resources; same queries as the save today.

## Migration Plan

No data migration. Existing blocks show their current conflicts on their page after deployment.
