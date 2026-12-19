## 1. Service

- [ ] 1.1 `BlockedTimeService.SaveAsync` saves without the cancel parameter and returns the saved block's conflict count; remove the set comparison and `ConflictsAsync` subtraction; verify by `BlockedTimeServiceTests` (save with conflicting booking keeps it, reason change saves)
- [ ] 1.2 Add `ConflictsOfAsync(actor, blockId)` listing bookings that conflict with the stored block (user, resources, interval, by start), empty for event blocks and ended blocks; verify by `BlockedTimeServiceTests` (partial instances, two blocks over one booking, cancelled and ended bookings not listed)
- [ ] 1.3 Add `CancelConflictingAsync(actor, blockId, bookingId)`: permission, conflict check and cancellation in one transaction, email with period and reason; rejected if the booking no longer conflicts; verify by `BlockedTimeServiceTests` and the email test for "Cancelled because of a block"

## 2. UI

- [ ] 2.1 `BlockedTimeEdit.razor`: remove the conflict panel; list conflicting bookings below the form with "Cancel booking" and confirmation; hide the list without conflicts; verify by bUnit tests of the page
- [ ] 2.2 Navigate to `/blocks/{id}` with "Block saved. {n} bookings conflict with it." when the save returns conflicts, else to `/blocks`; resx en/de; verify by bUnit tests
- [ ] 2.3 Remove resx keys only used by the block conflict dialog

## 3. Acceptance tests

- [ ] 3.1 Rebind changed scenarios of blocks, block-management-ui, booking-emails and app-layout; bind the new scenarios; remove "Kept booking not listed again", "New booking meanwhile" and block-management-ui "Abort" from `covered-scenarios.txt`; bind events "New booking before confirming" (moved from blocks); run these scenarios locally

## 4. Docs

- [ ] 4.1 Rewrite the conflicting bookings section of `docs/features/blocks.md`; screenshot of the block page with conflicts for the pull request; verify by the strict docs build
