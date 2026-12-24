## ADDED Requirements

### Requirement: Legal documents in the user menu
When at least one legal document is configured (see legal-documents), the user menu SHALL offer "Legal notice", "Privacy policy" and "Terms of use" for the configured documents, to visitors and signed-in users, on every page. A document given as URL SHALL open that URL, one given as a file its page. Without configured documents, the menu SHALL show none of these entries.

#### Scenario: Visitor sees the legal documents
- **GIVEN** the setting `Legal:LegalNotice:Url` is `https://example.org/imprint`
- **AND** the setting `Legal:PrivacyPolicy:Url` is `https://example.org/privacy`
- **WHEN** a visitor who is not signed in opens the user menu
- **THEN** it shows "Legal notice" and "Privacy policy" but not "Terms of use"

#### Scenario: Signed-in user sees the legal documents
- **GIVEN** the setting `Legal:LegalNotice:Url` is `https://example.org/imprint`
- **AND** signed-in user "jdoe" is named Jane Doe
- **WHEN** "jdoe" opens the user menu
- **THEN** it shows "Legal notice"

#### Scenario: No documents configured
- **GIVEN** no `Legal` setting is set
- **WHEN** a visitor who is not signed in opens the user menu
- **THEN** it shows no "Legal notice", "Privacy policy" or "Terms of use"
