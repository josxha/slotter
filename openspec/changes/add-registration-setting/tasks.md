## 1. Setting

- [ ] 1.1 Add `AccountOptions` (`Accounts:AllowRegistration`, default `true`), bind it in `Program.cs`, add the section to `appsettings.json`. Verify: `AccountOptionsTests` (default and bound value).

## 2. Pages

- [ ] 2.1 `Register.razor` and `ResendEmailConfirmation.razor` redirect to `/account/login` when registration is off, for GET and POST. Verify: `RegistrationSettingTests` with `SlotterWebFactory` (GET redirects; POST creates no account and sends no email; with `true` registration works as before).
- [ ] 2.2 `Login.razor` hides the registration and resend links when registration is off. Verify: `RegistrationSettingTests` (sign-in page HTML has the password-reset link but no link to `account/register` or `account/resend-email-confirmation`).
- [ ] 2.3 `UserMenu.razor` hides "Register" in both render modes when registration is off. Verify: bUnit test in `UserMenuTests` (or the existing layout test class).

## 3. Acceptance tests

- [ ] 3.1 Generalize the setting step (`the setting `<key>` is `<value>``) and bind the new scenarios of `local-accounts` and `app-layout`; list them in `covered-scenarios.txt`. Verify: run only these scenarios locally.

## 4. Docs

- [ ] 4.1 Add section "Accounts" to `docs/get-started/configuration.md` with the key, default and the note on unconfirmed accounts. Verify: `zensical build --strict`.
- [ ] 4.2 Mention on `docs/features/sign-in.md` that operators can turn off registration, linking the configuration section. Verify: docs build.
