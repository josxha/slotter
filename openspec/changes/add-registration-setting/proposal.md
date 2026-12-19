## Why

An operator who lets users sign in only through OIDC or LDAP cannot turn off self-registration. Visitors still see "Register" and can create local accounts at `/account/register`, which leads to unwanted duplicate accounts (#151).

## What Changes

- New setting `Accounts:AllowRegistration`, default `true`, so existing installations keep their behavior.
- With `false`:
  - the sign-in page links neither to registration nor to resending the confirmation email,
  - the user menu offers only "Log in" to anonymous visitors,
  - `/account/register` and `/account/resend-email-confirmation` show the sign-in page instead and create or send nothing, also for direct requests.
- Accounts created by administrators and by OIDC on first sign-in are not affected. Existing local accounts keep signing in with their password.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `local-accounts`: new requirement "Turn off self-registration"; "Sign in with a local password" links to registration and resending the confirmation email only while registration is allowed.
- `app-layout`: "User menu" offers "Register" only while registration is allowed.

## Impact

- New options class bound from section `Accounts`, `appsettings.json`.
- `Login.razor`, `UserMenu.razor`; a middleware in `Program.cs` blocks the registration pages.
- Unit/bUnit tests, acceptance scenarios, `docs/get-started/configuration.md` (new section "Accounts").
