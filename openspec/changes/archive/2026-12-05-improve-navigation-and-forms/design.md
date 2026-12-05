## Context

Small UI and rule changes collected from use of the test instance. No schema change.

## Decisions

### D1 Return to the list after saving

All management edit pages (resources, resource groups, options, opening hours, roles, users, blocked times) navigate to their list after a successful save. The snackbar is shown by the layout's `MudSnackbarProvider`, which survives client-side navigation. A new role is the exception: members can be added only after the role exists, so the page of the new role opens. Validation errors keep the form open as before.

### D2 Page title component

`AppPageTitle` renders `<PageTitle>{Title} | {App:Name}</PageTitle>`. All pages use it instead of `<PageTitle>`. Without a title it renders the instance name alone. `App:Name` defaults to `Slotter`, must not be empty (start-up validation) and replaces the hard-coded name in the app bar. Emails keep their current text; using the name there is out of scope.

### D3 User and language menu

- Interactive pages: `MudMenu` for the language (current language code as label) and for the user (person icon, user name from `sm` up). The user menu holds "Profile" (`/account/manage`) and "Log out" (form post to `account/logout`, as before).
- Static SSR pages (Identity account pages) cannot open a `MudMenu`. They render the same entries as plain links and a sign-out button in the app bar.
- Anonymous visitors get "Log in" and "Register" in the user menu instead of the navigation drawer.
- The navigation drawer keeps only feature and administration entries.

Alternative: keep account entries in the drawer on small screens. Rejected: the app bar has room for two icon buttons on every width, and one place is easier to find.

### D4 Permission categories

`Permissions.Categories` maps each category to its permissions; a unit test asserts every permission in `Permissions.All` is in exactly one category. Categories: Bookings (book resources, book for others, book without access, view bookings), Resources (manage resources, manage blocked times, manage opening hours), Users and roles (manage users, manage roles), System (view event log). Names from resx `PermissionCategory_<Name>`.

### D5 Discounts

`IsValidPrice` stays for resource prices and replacing values. Adding values accept `-MaxPrice` to `MaxPrice`, 2 decimals. `PriceCalculator.PerHour` returns `max(0, base + adds)`. Booking items store the clamped price; stored value prices keep their sign so the price table shows the discount. Selection lists show "+" only for positive surcharges (`OptionValueLabel`).

## Risks

- Pages that relied on staying open after save (e.g. adding exceptions to a new schedule) need a second click. Accepted per request.
