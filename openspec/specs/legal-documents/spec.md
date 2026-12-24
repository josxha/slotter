# legal-documents Specification

## Purpose

Lets operators publish a legal notice, a privacy policy and terms of use in Slotter, so the documents are reachable from every page and shown where personal data is collected.

## Requirements

### Requirement: Legal document settings
Each document SHALL be optional. The legal notice SHALL be set by `Legal:LegalNotice:Url`. The privacy policy and the terms of use SHALL each be set either by a URL (`Legal:PrivacyPolicy:Url`, `Legal:TermsOfUse:Url`) or by a Markdown file (`Legal:PrivacyPolicy:File`, `Legal:TermsOfUse:File`) with optional files per UI language (`Files:<culture>`, e.g. `Legal:PrivacyPolicy:Files:de`). Without any setting, Slotter SHALL behave as without this feature.

#### Scenario: Nothing configured
- **GIVEN** no `Legal` setting is set
- **WHEN** a visitor who is not signed in opens `/account/register`
- **THEN** the page has no terms of use checkbox and no privacy policy checkbox

### Requirement: Invalid legal document settings
Startup SHALL fail with a message naming the setting when a URL is not an absolute `http` or `https` URL, when a document has both a URL and a file, when per-language files are set without `File`, when a configured file cannot be read, or when a culture is not a supported UI language.

#### Scenario: URL and file
- **GIVEN** `Legal:TermsOfUse:Url` and `Legal:TermsOfUse:File` are both set
- **WHEN** the application starts
- **THEN** startup fails with a message naming `Legal:TermsOfUse`

#### Scenario: Relative URL
- **GIVEN** `Legal:LegalNotice:Url` is `imprint.html`
- **WHEN** the application starts
- **THEN** startup fails with a message naming `Legal:LegalNotice:Url`

### Requirement: Document pages
A privacy policy given as a file SHALL be shown at `/privacy-policy`, terms of use given as a file at `/terms-of-use`, with the tab titles "Privacy policy" and "Terms of use". The pages SHALL work without signing in. They SHALL show the file of the current UI language, else `File`. A document that is not configured as a file SHALL show the not-found page there.

#### Scenario: Privacy policy page
- **GIVEN** the privacy policy is a file with heading "Privacy at Example Lab"
- **WHEN** a visitor who is not signed in opens `/privacy-policy`
- **THEN** the page shows "Privacy at Example Lab"

#### Scenario: German file
- **GIVEN** the terms of use have a file and a German file with heading "Nutzungsbedingungen"
- **AND** the UI language is German
- **WHEN** a visitor who is not signed in opens `/terms-of-use`
- **THEN** the page shows "Nutzungsbedingungen"

#### Scenario: Fallback to the default file
- **GIVEN** the privacy policy is a file with heading "Privacy at Example Lab" and has no German file
- **AND** the UI language is German
- **WHEN** a visitor who is not signed in opens `/privacy-policy`
- **THEN** the page shows "Privacy at Example Lab"

#### Scenario: Privacy policy given as URL
- **GIVEN** the setting `Legal:PrivacyPolicy:Url` is `https://example.org/privacy`
- **WHEN** a visitor who is not signed in opens `/privacy-policy`
- **THEN** the not-found page is shown

### Requirement: Safe document content
Document files SHALL be rendered as Markdown with headings, paragraphs, lists, emphasis, tables and links. HTML in a file SHALL be shown as text, not rendered. Links SHALL keep only `http`, `https` and `mailto` targets and relative paths; other targets SHALL be shown as plain text. Images SHALL be shown as their alternative text.

#### Scenario: Script in a file
- **GIVEN** the privacy policy file contains `<script>alert(1)</script>`
- **WHEN** a visitor who is not signed in opens `/privacy-policy`
- **THEN** the page shows the text `<script>alert(1)</script>` and runs no script

#### Scenario: Script link
- **GIVEN** the privacy policy file contains a link "Contact" to `javascript:alert(1)`
- **WHEN** a visitor who is not signed in opens `/privacy-policy`
- **THEN** "Contact" is shown as plain text without link

### Requirement: Legal links on sign-in and registration pages
The sign-in page `/account/login` and the registration page `/account/register` SHALL show links "Legal notice", "Privacy policy" and "Terms of use" for the configured documents. A document given as URL SHALL link to that URL, one given as a file to its page.

#### Scenario: Links on the sign-in page
- **GIVEN** the setting `Legal:LegalNotice:Url` is `https://example.org/imprint`
- **AND** the privacy policy is a file
- **WHEN** a visitor who is not signed in opens `/account/login`
- **THEN** the page links "Legal notice" to `https://example.org/imprint` and "Privacy policy" to `/privacy-policy` but has no "Terms of use" link

#### Scenario: No links without documents
- **GIVEN** no `Legal` setting is set
- **WHEN** a visitor who is not signed in opens `/account/login`
- **THEN** the page has no "Legal notice", "Privacy policy" or "Terms of use" link
