# Tasks

## 1. Configuration and scheme

- [ ] 1.1 Add package `Microsoft.AspNetCore.Authentication.OpenIdConnect`; add `OidcOptions` (section `Oidc`, claim mapping) with start validation in `ConfigurationExtensions` and `AppSettings`; add the `Oidc` section to `appsettings.json` (disabled); verify with tests: enabled without authority or client id fails validation, disabled passes
- [ ] 1.2 Register scheme `oidc` in `Program.cs` when enabled (code flow, PKCE setting, `MapInboundClaims = false`, `SignInScheme` external, `OnRemoteFailure` redirect with status message); verify the login page shows the button with the mock provider and none when disabled

## 2. Account linking and sync

- [ ] 2.1 Add `LoginMethod.Oidc` (resx `User_LoginMethod_Oidc` en, de), `ApplicationUser.HasExternalProfile` if not yet on `main`, `SignInMethods.Oidc`, failure reasons `ProviderError`, `MissingClaims`, `AccountConflict` with resx texts (en, de); map method `oidc` in `SlotterSignInManager`; verify build and existing tests
- [ ] 2.2 Implement `OidcClaimMapper` (claims → profile values, user name fallback to email); verify with unit tests for mapping, fallback and missing claims
- [ ] 2.3 Implement `OidcUserSync` (lookup by subject, create with link, update non-empty fields, conflict checks); verify with database tests: create, first account is administrator, update, missing claim keeps value, conflict by user name and by email, lookup by subject after email change
- [ ] 2.4 Rework `ExternalLogin.razor` callback for `oidc` (sync, then `ExternalLoginSignInAsync` for deactivation and lockout checks, failure events and messages); record `ProviderError` in `OnRemoteFailure`; verify with integration tests (`WebApplicationFactory`, test external scheme that issues fixed claims): first sign-in, second sign-in with changed name, conflict message, locked account, deactivated account, provider error event

## 3. Provider-managed fields

- [ ] 3.1 `Manage/Email.razor`, `Manage/ChangePassword.razor`, `Manage/SetPassword.razor`, `ManageNavMenu`, `Manage/Index.razor`: read-only or note for externally managed accounts; remove the external logins entry from the account menu; add resx strings (en, de); verify with integration tests: email change and password POSTs rejected for OIDC accounts, accepted for local accounts
- [ ] 3.2 `ForgotPassword.razor`: no reset email for externally managed accounts; verify with an integration test against a recording email sender

## 4. Local testing and docs

- [ ] 4.1 Add service `oidc` (mock-oauth2-server, pinned version, profile `oidc`) to `compose.yaml`; add the `Oidc` table and provider setup to `docs/operations/configuration.md`, add `docs/user-guide/sign-in.md`, nav entries in `zensical.toml`; verify `zensical build --strict` and sign-in against the mock
- [ ] 4.2 Update `AGENTS.md` (OIDC in the stack line, `HasExternalProfile` rule); add a decision entry to `docs/development/decisions.md` (link by subject only, no email matching, one provider) linking this change's `design.md`; update the README feature list

## 5. Integration

- [ ] 5.1 Run `dotnet test` and verify all tests pass
- [ ] 5.2 Take screenshots (login with button, profile read-only, password page note, conflict message, German texts)
