## Context

The user menu (`UserMenu.razor`) renders in two modes: `MudMenu` on interactive pages and `StaticMenu` on static account pages. Sign-in and registration are static server-rendered pages. Configuration sections are bound to options classes in `Slotter/Configuration` and validated at startup (e.g. `AccountOptions`, email settings). Personal data download uses `[PersonalData]` properties of `ApplicationUser`. Backups export all tables as versioned NDJSON sections (decision 049). Slotter loads no external resources (fonts, scripts) and sets only cookies needed for sign-in, language, antiforgery and status messages.

## Goals / Non-Goals

**Goals:**
- Operators publish the three documents without patching Slotter.
- Terms acceptance and privacy policy confirmation at local registration, with the times stored.
- An operator-facing inventory of the personal data Slotter processes.

**Non-Goals:**
- Editing documents in the UI or storing them in the database.
- Asking existing accounts to accept, or asking again when documents change.
- Consent management for specific purposes, cookie banners.
- A footer or navigation entry.

## Decisions

- **Options class `LegalOptions`** (section `Legal`) with `LegalNotice.Url`, and `PrivacyPolicy`/`TermsOfUse` of type `LegalDocumentOptions { Url, File, Files }`. Validated at startup with `ValidateOnStart`, messages name the key. Mirrors `Label`/`Labels:<culture>` of user attributes.
- **Markdown files instead of inline text**: legal texts are long and multi-line; environment variables and JSON strings handle that badly. Operators mount the files into the container (e.g. next to `/app/Data`). Files are read once at startup into memory; a change needs a restart, like other settings. Alternative: text in configuration; rejected for the reason above. Alternative: editing in the UI; out of scope.
- **Markdig with `DisableHtml()`** renders Markdown; raw HTML is escaped. A post-processing step over the Markdig AST drops links whose scheme is not `http`, `https` or `mailto` (relative links stay) and keeps their text. Rendered once per file and culture at startup; output passed as `MarkupString`. Alternative: an HTML sanitizer over full Markdown with HTML; rejected, more surface and a second dependency. Recorded as a new decision in `docs/development/decisions.md`.
- **Pages `/privacy-policy` and `/terms-of-use`** are static server-rendered, `[AllowAnonymous]`, so they work without JavaScript and for crawlers. Not configured as file → `NotFound` (router's not-found page).
- **One component `LegalLinks`** lists the configured documents (label, href, external flag) from a `LegalDocuments` service; used in both render modes of `UserMenu` (after a divider, above the account entries) and on `Login.razor` and `Register.razor`. External URLs open in a new tab with `rel="noopener"`.
- **`ApplicationUser.TermsAcceptedAt` and `PrivacyPolicyConfirmedAt`** (`DateTime?`, UTC, `[PersonalData]`), set in `Register.razor` before `CreateAsync`. Migration `AddLegalConfirmations`. `[PersonalData]` puts it into the download. The backup format version increases if the backup writer needs it for the new columns (check decision 049).
- **Checkbox validation**: `bool AcceptTerms` and `bool ConfirmPrivacyPolicy` in the registration input model, each checked in `RegisterUser` only when its document is configured; errors added to the field's validation message store, so the message appears at the checkbox. No account, no email.
- **OIDC confirmation page `/account/confirm-legal-documents`** (static SSR): `ExternalLogin.razor` checks whether the subject is linked; if not and documents are configured, it redirects there instead of calling `OidcUserSync.CreateOrUpdateAsync`, keeping the external cookie (`Identity.External`, 5 minutes default) that holds the claims and the return URL. The page posts the checkboxes, reads `GetExternalLoginInfoAsync()` again, creates the account through `OidcUserSync` with both times, then signs in as the callback does. Missing or expired external cookie → sign-in page with the load-failed error. Shared checkbox component `LegalConfirmations` with `Register.razor`. Alternative: create the account first and block it until confirmed; rejected, it stores personal data before the confirmation and needs a gate on every page.
- **LDAP on the same page**: after the directory check succeeds and no account exists, the sign-in manager does not create the account but stores a pending sign-in (directory user id, remember-me, return URL) in a data-protected cookie valid 5 minutes and redirects to `/account/confirm-legal-documents`. On submit the page reads the cookie, looks the entry up again through `ILdapDirectory` (service bind, no password kept), creates the account through `LdapUserSync` with both times and signs in. Expired or tampered cookie → sign-in page. The page handles both sources through one pending-sign-in abstraction.
- **Privacy checkbox worded as confirmation of having read it**, not as consent: Art. 6 (1) (b) GDPR, not consent under (a), stays the legal basis, so withdrawing does not apply. The stored time documents that the Art. 13 information was given.
- **Privacy docs page `docs/get-started/privacy.md`** (nav "Self-hosting"): configuration of the documents (one table in `configuration.md`, linked) and a data inventory compiled from the model (`ApplicationDbContext`), logs, cookies and emails: data category, purpose, legal basis hint (Art. 6 GDPR), storage place, retention and deletion tools (data cleanup, event log retention, account deletion, backups), recipients (SMTP server, LDAP/OIDC provider), data subject rights supported (access: download; erasure: delete account; rectification: profile). German specifics: legal notice (§ 5 DDG), cookies only strictly necessary (§ 25 (2) TDDDG, no consent banner needed), no external resources. States that it is not legal advice.

## Risks / Trade-offs

- [Legal notice behind a menu whose label does not say so may be a weak case for "easy to recognize"] → Links also on sign-in and registration pages; a navigation entry can follow if needed (issue alternatives).
- [Operators must restart after editing a file] → Documented; matches all other settings.
- [Data inventory goes out of date when features add personal data] → AGENTS.md rule: features that store personal data update `docs/get-started/privacy.md`.
- [Markdig is a new dependency] → Widely used, BSD-2 licensed, no transitive dependencies.
