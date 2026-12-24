## 1. Settings and rendering

- [x] 1.1 Add `LegalOptions` (section `Legal`) with `LegalNotice:Url` and `PrivacyPolicy`/`TermsOfUse` (`Url`, `File`, `Files:<culture>`), bind and validate on start (absolute http/https URL, not URL and file, `Files` only with `File`, readable files, supported cultures). Verify: `LegalOptionsTests` (each invalid case names the key; nothing set is valid).
- [x] 1.2 Add Markdig and a `LegalDocuments` service that renders each file once at startup with `DisableHtml()` and drops links other than http, https, mailto and relative, and exposes the configured links. Verify: `LegalDocumentsTests` (HTML escaped, `javascript:` link becomes text, culture fallback, links list).

## 2. Pages and links

- [x] 2.1 Add static pages `/privacy-policy` and `/terms-of-use` (anonymous, tab titles, not-found when not a file). Verify: `LegalPagesTests` with `SlotterWebFactory` (content per culture, fallback, 404 for URL or unset).
- [x] 2.2 Add `LegalLinks` and show it in both render modes of `UserMenu.razor`, on `Login.razor` and on `Register.razor`. Verify: bUnit `UserMenuTests` (entries for visitor and signed-in user, none without settings); `LegalPagesTests` (sign-in page HTML has the links).
- [x] 2.3 Add resx keys (en, de) for menu entries, page titles, both checkboxes and their errors. Verify: acceptance scenario on German pages; `ResourceTests` if present.

## 3. Registration and personal data

- [x] 3.1 Add `ApplicationUser.TermsAcceptedAt` and `PrivacyPolicyConfirmedAt` (`[PersonalData]`) and migration `AddLegalConfirmations`; check the backup writer and restore handle the column. Verify: full `dotnet test Slotter.Tests` (model change); `BackupTests` round trip.
- [x] 3.2 `Register.razor`: terms and privacy policy checkboxes (each required when its document is configured, error at the checkbox, no account or email without it), store both times. Verify: `RegistrationPrivacyTests`/new `RegistrationTermsTests` with `SlotterWebFactory`.
- [x] 3.3 OIDC first sign-in: `ExternalLogin.razor` redirects unlinked subjects to `/account/confirm-legal-documents` when documents are configured; the page creates the account with both times after the checkboxes and signs in; shared `LegalConfirmations` component. Verify: `OidcSignInTests` (no account before confirming, account with times after, linked account not asked, expired external cookie → sign-in page).
- [x] 3.4 LDAP first sign-in: pending sign-in cookie instead of creating the account when documents are configured; the cookie holds the verified entry; the confirmation page creates the account with both times and signs in. Verify: `LdapSignInTests` with the fake directory (no account before confirming, account with times after, existing account not asked, account created meanwhile → sign-in page, cancel ends the pending sign-in, expired cookie → sign-in page, tampered cookie rejected).
- [x] 3.5 Personal data download contains both times. Verify: test of the download JSON.

- [x] 3.6 Invitation: `UserAdminService` adds `invitation=true` to the link of accounts without password; `ResetPassword.razor` shows and requires the checkboxes for accounts without password and a valid token, stores both times. Verify: tests with `SlotterWebFactory` (no password without checkbox, times after, reset of an existing password not asked).

## 4. Acceptance tests

- [x] 4.1 Bind the new scenarios of `legal-documents`, `app-layout`, `local-accounts`, `ldap-sign-in` (fake directory) and `oidc-sign-in` (test provider) (file settings through a temporary file) and list them in `covered-scenarios.txt`. Verify: run only these scenarios locally.
- [x] 4.2 Bind the `user-management` invitation scenarios. Verify: run them locally.

## 5. Docs

- [x] 5.1 Add section "Legal" to `docs/get-started/configuration.md` (keys, Docker mount example for the files). Verify: `zensical build --strict`.
- [x] 5.2 Add `docs/get-started/privacy.md` ("Privacy"): data inventory compiled from `ApplicationDbContext`, logs, cookies, emails and backups (category, purpose, place, retention and deletion, recipients), supported data subject rights, German specifics (DDG, TDDDG), not-legal-advice note; add to `zensical.toml` nav. Verify: docs build; every entity with user references or free text in `ApplicationDbContext` appears in the inventory.
- [x] 5.3 Mention the legal links and the registration checkboxes on `docs/features/sign-in.md`; add decision "Legal documents as Markdown files" to `docs/development/decisions.md`; add the AGENTS.md rule that features storing personal data update `docs/get-started/privacy.md`. Verify: docs build.
- [x] 5.4 Screenshots of user menu, sign-in page, registration and a document page for the pull request. Verify: images in the PR description.

## Workflow follow-up

- After the person confirms the pull request: archive with `/openspec-archive-change`, update spec links in docs to `openspec/specs/`, mark the pull request ready.
