## Why

Durations in the resource form are entered in minutes, so typical values like a 2-day cancellation deadline or a loan by the day (minimum duration 1440) have to be converted by hand (#44). The slot length is limited to 4 hours, so a resource lent only by whole days (e.g. a sewing machine) cannot be set up; the minimum duration of 1 day still allows a start at any slot. An option that does not exist yet cannot be created from the resource form; the user has to leave the form and lose the entered data (#45).

## What Changes

- The resource form takes slot length, minimum duration, buffer before, buffer after and cancellation deadline as a number with a unit (minutes, hours, days) in one field. A stored value is shown in the largest offered unit that divides it evenly. Storage and limits stay in minutes (#44).
- The slot length may be up to 1 day (1440 minutes) instead of 240 minutes. Day slots run from midnight to midnight.
- The resource form offers "New option": name and value names are entered directly in the resource form, without another form or dialog. The option is created and assigned when the resource is saved; values get price 0 and are usable by all. Prices and access are set later on the option page (#45).

Not part of the specs: the German term for options ("Varianten"). It is a translation, changed in the resx files once the name is decided (#45).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resource-management-ui`: new requirements "Durations with unit" and "New option from the resource form".
- `resources`: "Slot length and minimum duration" allows slot lengths up to 1 day.

## Impact

- Reusable duration field (`Components/Shared`), resource form component (`Bookables`), resource save creates new options in the same transaction, resx keys (en, de), slot length limit in `Resource`.
- New acceptance scenarios; `docs/features/` resource and option pages.
