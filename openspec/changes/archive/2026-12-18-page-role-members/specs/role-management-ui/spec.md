## ADDED Requirements

### Requirement: Page and search members
The member list of a role SHALL be sorted by user name and show 25 members per page. A search field SHALL filter it by user name, first name, last name and email, case-insensitive, with first and last name searchable together. Removing a member SHALL work from a filtered list.

#### Scenario: Many members
- **GIVEN** the role "Basic access" has 60 members
- **WHEN** the user opens the role "Basic access"
- **THEN** 25 members are listed and further pages are offered

#### Scenario: Search a member
- **GIVEN** the role "Basic access" has 60 members, among them "jdoe" with name "Jane Doe"
- **WHEN** the user searches "jane doe" in the members of "Basic access"
- **THEN** only "jdoe" is listed

#### Scenario: Remove from the filtered list
- **GIVEN** the role "Basic access" has 60 members, among them "jdoe"
- **WHEN** the user searches "jdoe" in the members of "Basic access", removes "jdoe" and confirms the dialog
- **THEN** "jdoe" no longer holds the role
