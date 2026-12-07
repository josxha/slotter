## ADDED Requirements

### Requirement: Sort and search participants
The participant list SHALL be sorted by registration time and sortable by clicking the column header of name, registration time, paid or completed. A search field SHALL filter it by name and email, case-insensitive.

#### Scenario: Search a participant
- **GIVEN** "jdoe" and "anna" are registered
- **WHEN** the manager searches "anna"
- **THEN** only "anna" is listed
