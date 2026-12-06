## ADDED Requirements

### Requirement: Remembered view
The page SHALL store the view chosen with "Day" or "Week" on the device and show it when the calendar is opened without a view in the URL. Without a stored choice it SHALL show the week on screens at least 960 px wide and the day on narrower screens, and store this. A view in the URL SHALL be shown without being stored.

#### Scenario: First visit on a wide screen
- **GIVEN** a browser 1280 px wide without a stored view
- **WHEN** the user opens `/calendar`
- **THEN** the week view is shown and the URL contains `view=week`

#### Scenario: First visit on a phone
- **GIVEN** a browser 400 px wide without a stored view
- **WHEN** the user opens `/calendar`
- **THEN** the day view is shown

#### Scenario: Choice is kept
- **GIVEN** the user selected "Day" on a wide screen
- **WHEN** the user opens `/calendar` again later on the same device
- **THEN** the day view is shown

#### Scenario: Shared link
- **GIVEN** the stored view is "Day"
- **WHEN** the user opens a link with `view=week`
- **THEN** the week view is shown and the stored view stays "Day"
