## ADDED Requirements

### Requirement: Sort the user list
The user list SHALL be sortable by clicking the column header of user name, full name, email or last activity, ascending or descending, across all pages. Accounts without the value SHALL come last in both directions; ties SHALL be ordered by user name.

#### Scenario: Sort by last activity
- **GIVEN** "zoe" was last active on 2027-01-01, "admin" on 2027-02-01 and "bob" never
- **WHEN** an administrator sorts by last activity ascending
- **THEN** the order is "zoe", "admin", "bob"
