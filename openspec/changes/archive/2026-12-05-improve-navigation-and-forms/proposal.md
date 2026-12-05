## Why

Several pages behave inconsistently: some forms stay open after saving, others return to the list. Browser tabs show only the page name, so several open Slotter tabs or instances are hard to tell apart. Account actions sit between the feature entries of the navigation, and the language buttons take space in the app bar. The role form lists all permissions in one flat list. Option values cannot express a discount.

## What Changes

- Saving a management form returns to its list and shows the success message there. Exception: a new role opens its page so members can be added.
- Browser tab title `{page} | {instance name}`; new setting `App:Name` (default `Slotter`), also shown in the app bar.
- User menu at the top right: user name (icon only on small screens) opens a menu with "Profile" and "Sign out". Sign-in and registration move there for anonymous visitors.
- Language selection as a dropdown left of the user menu.
- Role form groups permissions by category.
- Option values with price mode "adds" may have a negative price (discount). The price per hour of a booked resource is never below 0.
- Shorter message when a required option is missing: "Select Material." instead of "Select a value for Material.".

## Capabilities

### New Capabilities

- `app-layout`: tab title, instance name, user menu, language selection, return to the list after saving.

### Modified Capabilities

- `resource-options`: negative prices for adding values.
- `resources`: price per hour is at least 0.
- `role-management-ui`: permissions grouped by category in the role form.

## Impact

- `MainLayout`, `NavMenu`, `LanguageSwitcher`, new `UserMenu` and `AppPageTitle` components, all pages with `<PageTitle>`.
- Edit pages of resources, groups, options, opening hours, roles, users, blocked times.
- `AppOptions.Name`, `Permissions.Categories`, `ResourceRules`, `CatalogRules`, `PriceCalculator`, resx en/de.
- Docs: `docs/operations/configuration.md` (`App:Name`), user guide pages on options and roles.
