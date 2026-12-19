## 1. Setting

- [x] 1.1 Add `AllowLocalSignIn` (default `true`) to `AccountOptions`, `RegistrationAllowed` and an "OIDC only" helper; add the key to `appsettings.json`. Verify: `AccountOptionsTests`.
- [x] 1.2 Startup validation (`ValidateOnStart` on `AccountOptions`): fail when local sign-in is off and neither OIDC nor LDAP is enabled. Verify: test in `ConfigurationTests`.

## 2. Sign-in

- [x] 2.1 Reject local passwords in `Login.razor` and `SlotterSignInManager` (incl. LDAP fallback). Verify: `OidcOnlySignInTests`, `LdapWithoutLocalSignInTests` (local account rejected; LDAP account still signs in; fallback skipped).
- [x] 2.2 Sign-in page hides reset/registration/resend links and the form without LDAP; shows the provider button. Verify: `OidcOnlySignInTests` (rendered HTML).
- [x] 2.3 Forgot/reset password pages redirect to `/account/login`, GET and POST. Verify: `OidcOnlySignInTests` (no email, password unchanged).
- [x] 2.4 Direct challenge on `GET /account/login` in OIDC-only mode, not with `error`; shared helper with `perform-external-login`. Verify: `OidcOnlySignInTests` (302 to the provider authority with the callback carrying `ReturnUrl`; page rendered with `error`).
- [x] 2.5 `/account/signed-out` page and logout redirect in OIDC-only mode. Verify: `OidcOnlySignInTests` (logout redirects to the page; other modes keep the return URL).

- [x] 2.6 End sessions of password accounts while local sign-in is off (cookie check and circuit revalidation). Verify: `OidcOnlySignInTests` (cookie from before the switch is rejected), `LdapWithoutLocalSignInTests`.

## 3. User management

- [x] 3.1 `UserAdminService` rejects creating password accounts, set-password email and set password while local sign-in is off. Verify: `UserAdminServiceTests`.
- [x] 3.2 `UserList.razor` hides "New user", `UserEdit.razor` hides password actions. Verify: bUnit tests in `UserListPageTests` / `UserEditPageTests`.

## 4. Strings and acceptance tests

- [x] 4.1 New resx entries (en, de) for the signed-out page. Verify: existing resx completeness test.
- [x] 4.2 Bind the new scenarios of `local-accounts`, `oidc-sign-in`, `user-management`, `user-management-ui` (fake OIDC provider from the existing OIDC steps); list them in `covered-scenarios.txt`. Verify: run only these scenarios locally.

## 5. Docs

- [x] 5.1 Add `AllowLocalSignIn` to the "Accounts" table (spec links point to the change; archiving switches them to `openspec/specs/`) in `docs/get-started/configuration.md` with the warning about local administrators. Verify: `zensical build --strict`.
- [x] 5.2 Describe OIDC-only sign-in on `docs/features/sign-in.md`, linking the change's spec. Verify: docs build.
