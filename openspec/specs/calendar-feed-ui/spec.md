# calendar-feed-ui Specification

## Purpose

Profile page on which users create, copy, reset and turn off their calendar subscription link.

## Requirements

### Requirement: Calendar subscription page
`/account/manage/calendar` SHALL let signed-in users manage their subscription link (see calendar-feed). Without a link it SHALL explain the feature and offer "Create link". With a link it SHALL show the full link with a copy action, "Reset link" and "Turn off". The profile navigation SHALL have an entry "Calendar subscription".

#### Scenario: Create a link
- **GIVEN** "jdoe" has no subscription link
- **WHEN** "jdoe" opens `/account/manage/calendar`
- **AND** "jdoe" selects "Create link"
- **THEN** the page shows the subscription link of "jdoe"

### Requirement: Reset and turn off the link
"Reset link" SHALL replace the link with a new one after a confirmation that says the old link stops working. "Turn off" SHALL delete the link after a confirmation; the page then offers "Create link" again.

#### Scenario: Reset
- **GIVEN** "jdoe" has a subscription link
- **WHEN** "jdoe" opens `/account/manage/calendar`
- **AND** "jdoe" resets the subscription link
- **THEN** the page shows a different subscription link

#### Scenario: Turn off
- **GIVEN** "jdoe" has a subscription link
- **WHEN** "jdoe" opens `/account/manage/calendar`
- **AND** "jdoe" turns off the subscription link
- **THEN** the page offers "Create link"

### Requirement: Page without calendar subscriptions
With the setting `CalendarFeeds:Enabled` set to `false`, the profile navigation SHALL NOT show "Calendar subscription" and `/account/manage/calendar` SHALL show "not found".

#### Scenario: Turned off by the operator
- **GIVEN** the setting `CalendarFeeds:Enabled` is `false`
- **WHEN** "jdoe" opens `/account/manage`
- **THEN** the profile navigation has no entry "Calendar subscription"

### Requirement: Localized calendar subscription page
All texts of the calendar subscription page SHALL be available in English and German.

#### Scenario: German page
- **GIVEN** the UI language is German
- **WHEN** the user opens `/account/manage/calendar`
- **THEN** all labels are German
