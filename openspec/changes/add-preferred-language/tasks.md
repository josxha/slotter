## 1. Data

- [x] 1.1 Add nullable `PreferredCulture` (`[PersonalData]`, max length) to `ApplicationUser` and an EF Core migration. Verify: full `dotnet test Slotter.Tests` (model change); `ProfilePageTests` checks the personal data download; backup format version 8 (`BackupFormatTests`).

## 2. Page language

- [x] 2.1 Add `PreferredCultureProvider` with cache and register it before the cookie provider. Verify: `PreferredCulturesTests`.
- [x] 2.2 `/culture/set` stores the preferred culture for signed-in users, invalidates the cache and still writes the cookie. Verify: `PreferredCultureWebTests`.
- [x] 2.3 Set the preferred culture when null in `SlotterSignInManager.SignInWithClaimsAsync`, in registration and in `PreferredCultureMiddleware`. Verify: `PreferredCulturesTests` (password and LDAP sign-in, existing value kept, middleware), `PreferredCultureWebTests` (sign-in, registration, remembered session).

## 3. Emails

- [x] 3.1 Add `EmailCulture` and `CultureScope`; use them in `BookingEmailSender`, `RegistrationEmailSender` (incl. waiting-list emails) and `BookingHistory`. Verify: `BookingEmailTests`, `EventRegistrationServiceTests`, `PreferredCulturesTests` (fallback order).
- [x] 3.2 Render `AccountEmailSender`, `EventEmailSender` emails in the recipient's culture. Verify: `AccountEmailTests`, `EventServiceTests`.
- [x] 3.3 Render each announcement email in the recipient's culture. Verify: `AnnouncementEmailTests`.

## 4. Acceptance tests

- [ ] 4.1 Bind the new and changed scenarios of `account-language`, `app-layout`, `account-emails`, `booking-emails`, `event-registration` and `event-waiting-list` and list them in `covered-scenarios.txt`; update bindings of reworded steps. Verify: run these scenarios locally.

## 5. Documentation

- [ ] 5.1 Describe the account language in the user documentation (section "Language" in `docs/features/index.md`) and add the column to the data inventory in `docs/get-started/privacy.md`. Verify: `zensical build --strict`.
