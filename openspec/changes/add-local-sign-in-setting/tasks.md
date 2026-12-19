## 1. Setting

- [ ] 1.1 Add `AllowLocalSignIn` (default `true`) to `AccountOptions`, `RegistrationAllowed` and an "OIDC only" helper; add the key to `appsettings.json`. Verify: `AccountOptionsTests`.
- [ ] 1.2 Startup validation: fail when local sign-in is off and neither OIDC nor LDAP is enabled. Verify: test in `ConfigurationTests`.

## 2. Sign-in

- [ ] 2.1 Reject local passwords in `Login.razor` and `SlotterSignInManager` (incl. LDAP fallback). Verify: `LocalSignInSettingTests` with `SlotterWebFactory` (local account rejected; LDAP account still signs in; fallback skipped).
- [ ] 2.2 Sign-in page hides reset/registration/resend links and the form without LDAP; shows the provider button. Verify: `LocalSignInSettingTests` (rendered HTML).
- [ ] 2.3 Forgot/reset password pages redirect to `/account/login`, GET and POST. Verify: `LocalSignInSettingTests` (no email, password unchanged).
- [ ] 2.4 Direct challenge on `GET /account/login` in OIDC-only mode, not with `error`; shared helper with `perform-external-login`. Verify: `LocalSignInSettingTests` (302 to the provider authority with the callback carrying `ReturnUrl`; page rendered with `error`).
- [ ] 2.5 `/account/signed-out` page and logout redirect in OIDC-only mode. Verify: `LocalSignInSettingTests` (logout redirects to the page; other modes keep the return URL).

## 3. User management

- [ ] 3.1 `UserAdminService` rejects creating password accounts, set-password email and set password while local sign-in is off. Verify: `UserAdminServiceTests`.
- [ ] 3.2 `UserList.razor` hides "New user", `UserEdit.razor` hides password actions. Verify: bUnit tests in `UserListPageTests` / `UserEditPageTests`.

## 4. Strings and acceptance tests

- [ ] 4.1 New resx entries (en, de) for the signed-out page. Verify: existing resx completeness test.
- [ ] 4.2 Bind the new scenarios of `local-accounts`, `oidc-sign-in`, `user-management`, `user-management-ui` (fake OIDC provider from the existing OIDC steps); list them in `covered-scenarios.txt`. Verify: run only these scenarios locally.

## 5. Docs

- [ ] 5.1 Add `AllowLocalSignIn` to the "Accounts" table in `docs/get-started/configuration.md` with the warning about local administrators. Verify: `zensical build --strict`.
- [ ] 5.2 Describe OIDC-only sign-in on `docs/features/sign-in.md`, linking the change's spec. Verify: docs build.
