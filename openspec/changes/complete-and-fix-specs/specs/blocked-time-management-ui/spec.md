## MODIFIED Requirements

### Requirement: Manage blocked times permission
The permission catalog SHALL contain "Manage blocked times". Only signed-in users holding it SHALL access `/blocked-times` and its subpages. It SHALL be independent of "Manage resources".

#### Scenario: Without permission
- **GIVEN** a signed-in user with "Manage resources" but not "Manage blocked times"
- **WHEN** the user opens `/blocked-times`
- **THEN** the access denied page is shown

