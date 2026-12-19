## Why

When all users sign in through an OIDC provider, the sign-in page still shows the local user name and password form. Users enter their provider password there and fail, and they need an extra click on the provider button although it is their only way in (#152).

## What Changes

- New setting `Accounts:AllowLocalSignIn`, default `true`, in the `Accounts` section added by `add-registration-setting` (#151). Existing installations keep their behavior.
- With `false`:
  - passwords stored in Slotter no longer sign anyone in, also not through the LDAP fallback to local accounts; sessions of local accounts from before end at their next request,
  - registration is off, and password reset (`/account/forgot-password`, `/account/reset-password`) shows the sign-in page and sends nothing,
  - the sign-in page links neither to password reset nor to registration; it keeps the user name and password form only for LDAP,
  - user management no longer creates password accounts or sets passwords; existing local accounts stay listed and can be changed, deactivated and deleted.
- With `false`, OIDC enabled and LDAP disabled: opening `/account/login` (the "Log in" entry, or a page that needs an account) starts sign-in at the provider directly and keeps the return URL. A sign-in rejected with an error shows the sign-in page with the error and the provider button, so there is no redirect loop. Logging out shows `/account/signed-out` instead of returning to the previous page, which would sign the user in again.
- With `false` and neither OIDC nor LDAP enabled, Slotter refuses to start.
- No hidden emergency path for local administrators. Turning the setting back on is the emergency access.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `local-accounts`: new requirements "Turn off local sign-in", "Local sessions end", "Sign-in page without local sign-in", "No sign-in method left".
- `oidc-sign-in`: new requirements "Direct sign-in through the provider", "Signed-out page".
- `user-management`: new requirement "No password accounts while local sign-in is off".
- `user-management-ui`: new requirement "User pages while local sign-in is off".

## Impact

- `AccountOptions` (from `add-registration-setting`), startup validation, `appsettings.json`.
- `Login.razor`, `ForgotPassword.razor`, `ResetPassword.razor`, new `SignedOut.razor`, logout endpoint, a direct-challenge handler for `/account/login`.
- `UserAdminService` and `UserEdit.razor` / `UserList.razor`.
- Builds on `add-registration-setting` (#156, merged).
- Unit/bUnit tests, acceptance scenarios, `docs/get-started/configuration.md`, `docs/features/sign-in.md`.
