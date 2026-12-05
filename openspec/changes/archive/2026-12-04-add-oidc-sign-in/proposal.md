# Proposal

## Why

Users should sign in with the account of their organization's identity provider. Many providers (e.g. Shibboleth, Keycloak, Entra ID) offer OpenID Connect. Slotter has local accounts and LDAP, but no OIDC. The integration must be generic and configured through `appsettings.json`.

## What Changes

- Optional sign-in through one OpenID Connect provider (authorization code flow), configured in the `Oidc` section: authority, client id and secret, scopes, display name, claim mapping. Off by default.
- The login page shows a button for the provider next to the local login.
- First sign-in creates the account without a registration form; the account is linked to the provider's subject (`sub`), not matched by email or user name.
- Every sign-in updates first name, last name, email and mapped custom user attributes (e.g. a student number) from the claims.
- New login method `Oidc`. For OIDC and LDAP accounts, the fields that come from the provider (first name, last name, email) cannot be edited in Slotter. They have no local password: change, set and reset password are not offered.
- A user name or email already used by another account blocks the sign-in instead of taking that account over.
- Sign-ins and rejections are recorded in the event log with method `Oidc`.
- `compose.yaml` gets a mock OIDC provider for local testing.

Out of scope: several providers at once, single logout at the provider, roles from claims, custom user attributes (e.g. student number).

## Capabilities

### New Capabilities

- `oidc-sign-in`: sign-in through a configurable OpenID Connect provider, account creation and claim sync on sign-in, account linking rules, read-only provider-managed profile fields.

### Modified Capabilities

- `account-emails`: no password reset email for accounts managed by an external provider.
- `access-control`: first account through OIDC also becomes administrator.

## Impact

- New package `Microsoft.AspNetCore.Authentication.OpenIdConnect`.
- `Program.cs`, `Configuration/ConfigurationExtensions.cs`, `appsettings.json`: new `Oidc` section and authentication scheme.
- `Data/LoginMethod.cs`: value `Oidc` (stored as text, no migration for the enum; `AspNetUserLogins` already exists).
- `Components/Account/Pages/ExternalLogin.razor`: automatic account creation and sync instead of the email form.
- Account pages (`Manage/Email`, `Manage/ChangePassword`, `Manage/SetPassword`, `ForgotPassword`): blocked for OIDC and LDAP accounts. User management (change `add-user-management`) covers OIDC through `HasExternalProfile`.
- `EventLog/EventTypes.cs`: method `Oidc`, new failure reasons.
- Deployment behind a reverse proxy needs forwarded headers (`ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`) so the redirect URI uses `https`.
- The operator registers Slotter as client at the provider with redirect URI `https://<host>/signin-oidc`.
- Docs: `docs/operations/configuration.md` (`Oidc` section), `docs/user-guide/sign-in.md`.
