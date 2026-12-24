## Why

Operators who run Slotter publicly often must show a legal notice, a privacy policy and terms of use (for example § 5 DDG in Germany, Art. 13 GDPR at registration). Slotter has no place for these documents, no way to make new users accept terms, and operators have no overview of the personal data Slotter processes, which they need to write their privacy policy and records of processing (#147).

## What Changes

- New optional settings in section `Legal`: a URL for the legal notice; a URL or a Markdown file for the privacy policy and for the terms of use, with files per UI language. Nothing configured keeps today's behavior.
- Documents given as a file get their own public pages `/privacy-policy` and `/terms-of-use`. Raw HTML is not rendered; links are limited to `http`, `https` and `mailto`.
- The user menu lists the configured documents on every page, for visitors and signed-in users.
- The sign-in and registration pages show the links on the page.
- Registration of local accounts: with terms configured, an unchecked "I accept the terms of use" checkbox is required; with a privacy policy configured, an unchecked "I have read the privacy policy" checkbox is required. Both times are stored.
- First LDAP or OIDC sign-in without an account: a confirmation page with the same checkboxes comes before the account is created. Existing accounts are not asked.
- Invitation by an administrator: setting the first password through the invitation link requires the same checkboxes. Accounts an administrator creates with a password, and password resets, are not asked.
- The personal data download includes both times.
- New docs page for operators: which personal data Slotter processes, for what, where, how long, who receives it, and which tools support data subject rights; written against the GDPR and German law (DDG, TDDDG). States that it is not legal advice.

## Capabilities

### New Capabilities

- `legal-documents`: settings for legal notice, privacy policy and terms of use, the public document pages and the links on the sign-in and registration pages.

### Modified Capabilities

- `app-layout`: "User menu" lists the configured legal documents.
- `ldap-sign-in`: new requirement "Legal documents on first sign-in"; "Account from the directory" waits for it.
- `oidc-sign-in`: new requirement "Legal documents on first sign-in"; "Account creation on first sign-in" waits for it.
- `user-management`: new requirement "Legal documents when accepting an invitation".
- `local-accounts`: new requirements "Accept the terms of use at registration" and "Confirm the privacy policy at registration"; "Personal data" includes both times.

## Impact

- New options class for section `Legal`, validated at startup; Markdown rendering (new NuGet dependency).
- New pages `/privacy-policy`, `/terms-of-use`; `UserMenu.razor`, `Login.razor`, `Register.razor`.
- `ApplicationUser` gets both times (migration); personal data download.
- Unit/bUnit tests, acceptance scenarios.
- Docs: `docs/get-started/configuration.md` (section "Legal"), new `docs/get-started/privacy.md`, `docs/features/sign-in.md`.
