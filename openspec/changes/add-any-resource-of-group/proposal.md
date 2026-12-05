## Why

Some resources of a group are interchangeable for many users, e.g. several similar 3D printers. Today the user picks one printer first and then sees only its free times, so a free time on another printer stays hidden. Users who do not care which machine they get want to pick the time first and then one of the machines that are free.

## What Changes

- On `/book`, each selected group with at least two resources the user may book offers a chip "Any of <group>" above its resources. It can be combined with single resources of other groups.
- With "Any of <group>", the calendar and the start times show when at least one resource of the group is free (together with the other selected resources).
- After the start time, the page lists the free resources of the group; the first is preselected. Options, details and price follow for the chosen resource.
- The booking stores the chosen resource. No new data, no change to rules, conflicts or emails.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `booking-ui`: resource selection with "Any of <group>", start times with candidates, new step "Resource choice".

## Impact

- `BookingSlots` and `BookingService.GetFreeStartsAsync` take candidate sets; new `BookingService.GetFreeResourcesAsync`.
- `BookingWizard.razor`, resx en/de, `docs/user-guide/bookings.md`.
- Out of scope: assigning a resource automatically without showing the choice; marking groups as interchangeable; "any" in the staff edit form.
