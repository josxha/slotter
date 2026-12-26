## ADDED Requirements

### Requirement: Status messages
The result of an action (success, warning or error) SHALL be shown as a status message on the page where the action happened or the page it leads to. A status message SHALL stay until the user dismisses it or opens another page; it SHALL NOT disappear on its own.

#### Scenario: Message stays
- **WHEN** a user saves the resource group "3D printers"
- **AND** 10 seconds pass
- **THEN** the resource group list is shown with a success message

#### Scenario: Dismiss a message
- **GIVEN** a user saved the resource group "3D printers"
- **WHEN** the user dismisses the success message
- **THEN** no status message is shown

#### Scenario: Another page clears the message
- **GIVEN** a user saved the resource group "3D printers"
- **WHEN** the user opens `/resources`
- **THEN** no status message is shown

### Requirement: Announced status messages
Assistive technology SHALL announce a status message when it appears, without moving the focus. Error messages SHALL be announced at once; success messages and warnings SHALL be announced without interrupting.

#### Scenario: Error announced at once
- **WHEN** a user saves a resource without name
- **THEN** the error message is announced at once
- **AND** the focus stays on the save button

#### Scenario: Success announced without interrupting
- **WHEN** a user saves the resource group "3D printers"
- **THEN** the success message is announced without interrupting

### Requirement: New action replaces messages
The status messages of an action SHALL replace those of the previous action on the same page. All messages of one action SHALL be shown together.

#### Scenario: Success replaces an error
- **GIVEN** "Prusa MK4" belongs to "3D printing"
- **AND** the group "Old machines" without resources
- **WHEN** the user deletes "3D printing"
- **AND** the user deletes "Old machines"
- **THEN** only the success message is shown

### Requirement: Status messages in view
An error or warning message SHALL be in view when it appears. A success message SHALL NOT change the scroll position.

#### Scenario: Error above the view
- **GIVEN** a user scrolled to the account actions on the page of "ben"
- **AND** "ben" was deleted in the meantime
- **WHEN** the user deactivates "ben" and confirms
- **THEN** the error message is in view
