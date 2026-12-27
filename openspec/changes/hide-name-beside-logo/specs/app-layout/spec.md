## MODIFIED Requirements

### Requirement: Browser tab title
The browser tab title SHALL be "{page name} | {instance name}". The instance name SHALL come from the setting `App:Name` (default "Slotter", not empty) and SHALL also be shown in the page header, unless it is turned off (see "Instance name in the page header").

#### Scenario: Resource list
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** an authorized user opens `/resources`
- **THEN** the tab title is "Resources | Lab booking"

#### Scenario: Default name
- **GIVEN** `App:Name` is not set
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the tab title is "Home | Slotter"

## ADDED Requirements

### Requirement: Instance name in the page header
The page header SHALL show the instance name next to the logo on every page. With the setting `App:ShowNameInHeader` set to `false`, it SHALL show only the logo, for logos that already contain the name. The browser tab title and the logo's alternative text SHALL keep the instance name.

#### Scenario: Name next to the logo
- **GIVEN** `App:Name` is "Lab booking"
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the page header shows "Lab booking"

#### Scenario: Logo without name
- **GIVEN** `App:Name` is "Lab booking"
- **AND** the setting `App:Logo` is a PNG file
- **AND** the setting `App:ShowNameInHeader` is `false`
- **WHEN** a visitor who is not signed in opens `/`
- **THEN** the page header shows the configured logo
- **AND** the page header does not show "Lab booking"
- **AND** the tab title is "Home | Lab booking"
