# Design

## Context

- Identity cookies are set up with `IdentityConstants.ExternalScheme` as default sign-in scheme. The Identity template pages `ExternalLogin.razor`, `ExternalLoginPicker.razor` and `Manage/ExternalLogins.razor` exist but no external scheme is registered.
- `ExternalLogin.razor` currently asks for an email and sends a confirmation link. With `RequireConfirmedAccount = true`, a new external user could not sign in without email.
- LDAP sign-in (`LdapUserSync`) creates or updates accounts by user name and refuses to take over local accounts. Its fields are overwritten on every sign-in, but the account pages still allow editing email and setting a password.
- `SlotterUserManager.CreateAsync` makes the first account administrator and records `AccountCreated` with the login method.
- `SlotterSignInManager.SignInWithClaimsAsync` records successful sign-ins; the method comes from `ClaimTypes.AuthenticationMethod` (Identity sets it to the external scheme name).
- Providers publish their endpoints through discovery (`/.well-known/openid-configuration`). Standard claims: `sub`, `email`, `given_name`, `family_name`, `preferred_username`. Custom claims (e.g. a student number) need the provider operator to release them. `sub` can be public or pairwise depending on provider configuration. Not every provider advertises PKCE. Which claims a client receives is decided by the provider operator.

## Goals / Non-Goals

**Goals:**
- One generic OIDC provider, configured only through `appsettings.json` / environment variables.
- Automatic account creation and profile sync, no registration step.
- No account takeover through email or user name.
- Provider-managed fields read-only for OIDC and LDAP accounts.

**Non-Goals:**
- Several OIDC providers at the same time.
- Single logout at the provider (`end_session_endpoint`). Signing out ends only the Slotter session.
- Roles or permissions from claims.
- Custom attributes such as the student number (separate use case).
- Linking an existing local account to OIDC through the UI.

## Decisions

### Configuration section `Oidc`

```json
"Oidc": {
  "Enabled": false,
  "DisplayName": "Organization account",
  "Authority": "",
  "ClientId": "",
  "ClientSecret": "",
  "UsePkce": true,
  "GetClaimsFromUserInfoEndpoint": true,
  "RequireHttpsMetadata": true,
  "ClaimMapping": {
    "UserName": "preferred_username",
    "Email": "email",
    "FirstName": "given_name",
    "LastName": "family_name",
    "Attributes": { "student-number": "student_id" }
  }
}
```

- `OidcOptions` with `ValidateOnStart`: `Authority` and `ClientId` required when enabled, `Authority` an absolute URI, `Scopes` contains `openid`.
- `Scopes` is not in `appsettings.json`: configuration merges arrays by index, so a list there could not be shortened by environment variables. An empty list means the default `openid profile email` (`OidcOptions.EffectiveScopes`).
- The handler options (`OpenIdConnectOptions`, named `oidc`) are configured from the validated `IOptions<OidcOptions>`; only `Enabled` and `DisplayName` are read at registration.
- `ClaimMapping:Attributes` maps keys of custom user attributes (`Users:Attributes`, change `add-user-attributes`) to claim names. Start validation rejects keys missing in `UserAttributeCatalog`. This change registers an `IUserAttributeSource` for `LoginMethod.Oidc` with the mapped keys; the attribute UI then shows them read-only. Values are written with `UserAttributeStore.SetAsync`; an empty claim clears the value.
- Secret through environment variable `Oidc__ClientSecret` or user secrets, not in the file.
- `UsePkce` default true; providers that ignore the parameter still work. Can be turned off for providers that reject it.
- Alternative considered: provider list (`Oidc:Providers[]`). Rejected for now: one provider covers the known deployment and keeps configuration and tests simple. The scheme name `oidc` and option type allow extending later.

### Authentication scheme

- `AddOpenIdConnect("oidc", …)` only when enabled; `SignInScheme = IdentityConstants.ExternalScheme`, `ResponseType = code`, `CallbackPath = /signin-oidc`, `SaveTokens = false`, `MapInboundClaims = false` so claim names match the configured mapping.
- `OnRemoteFailure`: redirect to `/account/login?error=ProviderError`, record `SignInFailed` (method `Oidc`, reason `ProviderError`), `HandleResponse()`. The error text from the provider goes to `ILogger`, not to the page.
- The existing `ExternalLoginPicker` shows the button because the scheme has a display name. Linking accounts by hand is out of scope and would bypass the linking rule (see below).

### Account linking and sync (`OidcUserSync`)

- New service in `Slotter/Authentication`, mirrors `LdapUserSync`. Input: `ExternalLoginInfo.ProviderKey` (the `sub` claim, the only link key) and the claims, mapped with `OidcOptions.ClaimMapping`.
- Lookup with `UserManager.FindByLoginAsync("oidc", sub)` (table `AspNetUserLogins`).
- Not found: user name = mapped user name claim, else email claim, else reject (`MissingClaims`). Reject (`AccountConflict`) if `FindByNameAsync` or a case-insensitive email match returns any account. Otherwise create through `SlotterUserManager.CreateWithLoginAsync`: account, first-admin rule and `AddLoginAsync` in one transaction, `AccountCreated` after the commit. A failed link rolls back the account; deleting it afterwards would fail for the first account (last administrator).
- An email with `email_verified` = false is ignored on create and update, and is not used as user name. Without the claim the email is trusted.
- Found: overwrite email, first name, last name and mapped custom attributes with non-empty claim values; if the new email or user name is used by another account, keep the old value and log a warning. `EmailConfirmed = true`.
- Claim mapping logic in a pure helper (`OidcClaimMapper`) without EF Core, unit-tested.
- Alternative considered: match existing accounts by email. Rejected: a local account can claim any address, so matching by email lets the wrong person take over an account.

### `ExternalLogin.razor`

- Callback only: calls `OidcUserSync` (creates and links the account if needed; skips the update for a locked-out account), then signs in through `SignInManager.ExternalLoginSignInAsync("oidc", sub, …)`. That path runs `CanSignInAsync` (deactivated accounts, recorded with reason `Deactivated` by the user management change) and the lockout check (`/account/lockout`, `LockedOut` event). Email is confirmed, so `RequireConfirmedAccount` does not block.
- The template's email form for unknown external users is removed: `oidc` is the only external scheme and never needs it.
- Rejections redirect to `/account/login?error=<code>`; the login page shows the localized text `Login_Error_<code>` for known codes. The status cookie is not used here: it is `SameSite=Strict`, and browsers may drop it on the redirect chain that starts at the provider.
- The `link-external-login` endpoint and `Manage/ExternalLogins.razor` are removed, so no account can be linked by hand.
- The login page hides the external sign-in panel when no external scheme is registered.

### Login method and read-only fields

- `LoginMethod.Oidc` (stored as text; no migration).
- Use `ApplicationUser.HasExternalProfile` (`LoginMethod != Password`, from the user management change). If that change is not merged first, this change adds the same property with the same name.
- `Manage/Email.razor`: read-only email and note for externally managed accounts; POST handler refuses changes.
- `Manage/ChangePassword.razor`, `Manage/SetPassword.razor`: note instead of form; `ManageNavMenu` hides the password entry.
- `ForgotPassword.razor`, `ResetPassword.razor`: no token and no reset for externally managed accounts; same confirmation page.
- Two-factor pages redirect externally managed accounts to the profile with a note; `ManageNavMenu` hides the entry. LDAP and OIDC sign-in never ask for a second factor, so a locally enabled 2FA would give false protection.
- `Manage/Index.razor` shows first and last name read-only for these accounts (currently not shown).
- User management (change `add-user-management`) already uses `HasExternalProfile` for name, email and password actions; `Oidc` is covered without further changes. Add resx keys `User_LoginMethod_Oidc` (en, de).

### Events

- `SignInMethods.Oidc = "Oidc"`; `SlotterSignInManager.MethodOf` maps authentication method `oidc` to it.
- New `SignInFailureReasons`: `ProviderError`, `MissingClaims`, `AccountConflict`. Resx texts for failure reasons exist per reason; add the three (en, de).

### Local testing

- `compose.yaml`: service `oidc` with `ghcr.io/navikt/mock-oauth2-server` (pinned version) under profile `oidc`, port 8090, interactive login page that accepts any user name and lets the tester enter claims. `appsettings.Development.json` stays without OIDC.
- Tests: unit tests for `OidcClaimMapper` and options validation; database tests for `OidcUserSync` (create, first admin, update, missing claim keeps value, conflict by name and email, lookup by subject after email change); integration tests with `WebApplicationFactory` and a test external scheme that issues fixed claims, covering the callback, lockout, provider error, blocked email/password changes and no password reset email for OIDC accounts. The mock provider is for manual checks only.

### Documentation

- `docs/operations/configuration.md`: table for the `Oidc` section, provider registration (redirect URI `https://<host>/signin-oidc`, scopes, claims), forwarded headers, local mock.
- `docs/user-guide/sign-in.md`: signing in with the provider button, which profile fields are managed by the provider; links the `oidc-sign-in` spec instead of repeating its rules.
- Nav entries in `zensical.toml`; `zensical build --strict` passes.
- The test provider is started with `docker compose --profile oidc up oidc`; Slotter runs with `dotnet run` against `http://localhost:8090/default`, because the browser and the container would need the same issuer host.

### Reverse proxy

- Behind a TLS-terminating proxy the redirect URI must be `https`. Use the built-in `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`; documented in `docs/operations/configuration.md`. No code change.

## Risks / Trade-offs

- Pairwise or changed `sub` at the IdP creates a new account for the same person → Linking only by `sub` is deliberate; an administrator can delete the duplicate. Ask the provider operator for a stable `sub` (public or persistent pairwise).
- A user who already has a local account with the same email cannot sign in through OIDC → Clear message; an administrator removes or renames the local account. No automatic merge.
- Making email read-only for LDAP accounts changes current behavior → It was overwritten on the next LDAP sign-in anyway.
- PKCE on by default may fail with providers that reject unknown parameters → `UsePkce` setting.
- Claims not released by the IdP leave fields empty on first sign-in → Visible in the profile; request the claims from the provider operator.
