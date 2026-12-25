## 1. Data

- [ ] 1.1 Add nullable `PreferredCulture` (`[PersonalData]`, max length) to `ApplicationUser` and an EF Core migration. Verify: full `dotnet test Slotter.Tests` (model change); personal data download test checks the field.

## 2. Page language

- [ ] 2.1 Add `PreferredCultureRequestCultureProvider` with cache and register it before the cookie provider. Verify: unit tests for signed-in with/without preferred culture, unsupported value, signed out.
- [ ] 2.2 `/culture/set` stores the preferred culture for signed-in users, invalidates the cache and still writes the cookie. Verify: `SlotterWebFactory` tests for signed-in and anonymous requests.
- [ ] 2.3 Set the preferred culture when null in `SlotterSignInManager.SignInWithClaimsAsync`, in registration and in `AccountActivity`. Verify: tests for password, LDAP and OIDC sign-in, registration, remembered session, existing value kept.

## 3. Emails

- [ ] 3.1 Add `EmailCulture` and `CultureScope`; use them in `BookingEmailSender`, `RegistrationEmailSender`, waiting-list emails and `BookingHistory`. Verify: existing sender tests plus preferred-language cases.
- [ ] 3.2 Render `AccountEmailSender`, `EventEmailSender` emails in the recipient's culture. Verify: tests for password reset, invitation without preferred language, event assigned.
- [ ] 3.3 Render announcements once per recipient culture. Verify: `AnnouncementEmailSender` test with English and German recipients.

## 4. Acceptance tests

- [ ] 4.1 Bind the new and changed scenarios of `account-language`, `app-layout`, `account-emails`, `booking-emails`, `event-registration` and `event-waiting-list` and list them in `covered-scenarios.txt`; update bindings of reworded steps. Verify: run these scenarios locally.

## 5. Documentation

- [ ] 5.1 Describe the account language in the user documentation (section "Language" in `docs/features/index.md`) and add the column to the data inventory in `docs/get-started/privacy.md`. Verify: `zensical build --strict`.
