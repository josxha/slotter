## Why

The cancellation deadline is entered in minutes, so typical values like 2 days have to be converted by hand (#44). An option that does not exist yet cannot be created from the resource form; the user has to leave the form and lose the entered data (#45).

## What Changes

- The resource form takes the cancellation deadline as a number with a unit (minutes, hours, days). A stored value is shown in the largest unit that divides it evenly. Storage and limits stay in minutes (#44).
- The resource form offers "New option". It opens the option form without leaving the resource form; after saving, the new option is assigned to the resource and the entered data stays (#45).

Not part of the specs: the German term for options ("Varianten"). It is a translation, changed in the resx files once the name is decided (#45).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resource-management-ui`: new requirements "Cancellation deadline with unit" and "New option from the resource form".

## Impact

- Resource form component (`Bookables`), option form reused in a dialog, resx keys (en, de).
- New acceptance scenarios; `docs/features/` resource and option pages.
