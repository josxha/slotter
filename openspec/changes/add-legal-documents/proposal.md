## Why

Operators who run Slotter publicly often must show a legal notice, a privacy policy and terms of use (for example § 5 DDG in Germany, Art. 13 GDPR at registration). Slotter has no place for these documents, no way to make new users accept terms, and operators have no overview of the personal data Slotter processes, which they need to write their privacy policy and records of processing (#147).

## What Changes

- New optional settings in section `Legal`: a URL for the legal notice; a URL or a Markdown file for the privacy policy and for the terms of use, with files per UI language. Nothing configured keeps today's behavior.
- Documents given as a file get their own public pages `/privacy-policy` and `/terms-of-use`. Raw HTML is not rendered; links are limited to `http`, `https` and `mailto`.
- The user menu lists the configured documents on every page, for visitors and signed-in users.
- The sign-in and registration pages show the links on the page.
- Registration of local accounts: with terms configured, an unchecked "I accept the terms of use" checkbox is required and the acceptance time is stored; with a privacy policy configured, a notice links to it (no checkbox). LDAP and OIDC sign-in are unchanged.
- The personal data download includes the time the terms were accepted.
- New docs page for operators: which personal data Slotter processes, for what, where, how long, who receives it, and which tools support data subject rights; written against the GDPR and German law (DDG, TDDDG). States that it is not legal advice.

## Capabilities

### New Capabilities

- `legal-documents`: settings for legal notice, privacy policy and terms of use, the public document pages and the links on the sign-in and registration pages.

### Modified Capabilities

- `app-layout`: "User menu" lists the configured legal documents.
- `local-accounts`: new requirements "Accept the terms of use at registration" and "Privacy notice at registration"; "Personal data" includes the acceptance time.

## Impact

- New options class for section `Legal`, validated at startup; Markdown rendering (new NuGet dependency).
- New pages `/privacy-policy`, `/terms-of-use`; `UserMenu.razor`, `Login.razor`, `Register.razor`.
- `ApplicationUser` gets the acceptance time (migration); personal data download.
- Unit/bUnit tests, acceptance scenarios.
- Docs: `docs/get-started/configuration.md` (section "Legal"), new `docs/get-started/privacy.md`, `docs/features/sign-in.md`.
