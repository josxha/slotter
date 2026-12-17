## Why

The cancellation deadline is entered in minutes, so typical values like 2 days have to be converted by hand (#44). An option that does not exist yet cannot be created from the resource form; the user has to leave the form and lose the entered data (#45).

## What Changes

- The resource form takes the cancellation deadline as a number with a unit (minutes, hours, days). A stored value is shown in the largest unit that divides it evenly. Storage and limits stay in minutes (#44).
- The resource form offers "New option": name and value names are entered directly in the resource form, without another form or dialog. The option is created and assigned when the resource is saved; values get price 0 and are usable by all. Prices and access are set later on the option page (#45).

Not part of the specs: the German term for options ("Varianten"). It is a translation, changed in the resx files once the name is decided (#45).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resource-management-ui`: new requirements "Cancellation deadline with unit" and "New option from the resource form".

## Impact

- Resource form component (`Bookables`), resource save creates new options in the same transaction, resx keys (en, de).
- New acceptance scenarios; `docs/features/` resource and option pages.
