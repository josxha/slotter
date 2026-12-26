# calendar-feed Specification

## Purpose

Personal calendar subscription: a secret link per user that calendar apps read to show the user's bookings and events and to follow their changes.

## Requirements

### Requirement: Subscription link
Each signed-in user SHALL be able to have at most one subscription link `/calendar/{token}.ics`, rebased on `App:PublicUrl`. The token SHALL be random, unguessable and at least 128 bits strong. The feed SHALL be readable without signing in and SHALL belong to the user who created the link. No permission SHALL be needed.

#### Scenario: Read without signing in
- **GIVEN** "jdoe" created a subscription link
- **WHEN** the link is requested without signing in
- **THEN** an iCalendar file with the items of "jdoe" is returned

#### Scenario: Links differ
- **GIVEN** "jdoe" and "anna" created a subscription link
- **THEN** the two links differ

### Requirement: Feed content
The feed SHALL be an iCalendar file (RFC 5545) with one entry per item: the user's own uncancelled bookings and the scheduled events the user is registered for or responsible for. Each entry SHALL have a stable identifier, the resource or event name as title, start and end as absolute times, the time of the last change and a link to the booking or event page. An event the user is registered for and responsible for SHALL appear once.

#### Scenario: Bookings and events
- **GIVEN** "jdoe" has a booking of "Laser cutter" tomorrow 10:00–11:00 and is registered for "Laser introduction" in 3 days
- **WHEN** the subscription link of "jdoe" is requested
- **THEN** the feed has an entry "Laser cutter" tomorrow 10:00–11:00 and an entry "Laser introduction" with a link to its event page

#### Scenario: Responsible and registered
- **GIVEN** "assistant" is responsible for "Laser introduction" and registered for it
- **WHEN** the subscription link of "assistant" is requested
- **THEN** the feed has one entry "Laser introduction"

### Requirement: Only own items in the feed
The feed SHALL NOT contain bookings of other users, including bookings the user made for them, bookings of events, or events the user may only register for.

#### Scenario: Booking made for another user
- **GIVEN** "assistant" booked "Laser cutter" for "jdoe" tomorrow
- **WHEN** the subscription link of "assistant" is requested
- **THEN** the feed has no entry "Laser cutter"

### Requirement: Feed period
The feed SHALL contain the items that ended at most 30 days ago and all later items.

#### Scenario: Old booking
- **GIVEN** "jdoe" has a booking that ended 31 days ago and one that ended 29 days ago
- **WHEN** the subscription link of "jdoe" is requested
- **THEN** the feed has only the booking that ended 29 days ago

### Requirement: Changes reach the feed
Each request SHALL return the current state. A changed booking or event SHALL keep its identifier and show the new values. Cancelled bookings, cancelled registrations and cancelled events SHALL be left out.

#### Scenario: Changed booking
- **GIVEN** the booking of "jdoe" was moved to 14:00–15:00
- **WHEN** the subscription link of "jdoe" is requested
- **THEN** the entry of the booking has the same identifier as before and reads 14:00–15:00

#### Scenario: Cancelled booking
- **GIVEN** "jdoe" cancelled the booking of "Laser cutter"
- **WHEN** the subscription link of "jdoe" is requested
- **THEN** the feed has no entry "Laser cutter"

### Requirement: Invalid links
A link that was reset or turned off, a link of a deactivated or deleted account and an unknown token SHALL answer "not found" with no content.

#### Scenario: Reset link
- **GIVEN** "jdoe" reset the subscription link
- **WHEN** the old link is requested
- **THEN** "not found" is returned

#### Scenario: Deactivated account
- **GIVEN** the account of "jdoe" with a subscription link is deactivated
- **WHEN** the link is requested
- **THEN** "not found" is returned

### Requirement: Turn off calendar subscriptions
The setting `CalendarFeeds:Enabled` (default `true`) SHALL control the feature. With `false`, every subscription link SHALL answer "not found" and users SHALL NOT be able to create links. Existing links SHALL be kept and SHALL work again when the setting is `true`.

#### Scenario: Turned off
- **GIVEN** the setting `CalendarFeeds:Enabled` is `false`
- **AND** "jdoe" has a subscription link from before
- **WHEN** the link is requested
- **THEN** "not found" is returned

### Requirement: Subscription link events
The system SHALL record in the event log when a user creates, resets or turns off the subscription link. The token SHALL NOT be recorded.

#### Scenario: Link created
- **WHEN** "jdoe" creates a subscription link
- **THEN** an event "calendar subscription link created" with "jdoe" as actor is recorded
