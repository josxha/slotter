## MODIFIED Requirements

### Requirement: Backup sections
A backup SHALL hold one or more of these sections: resources (with groups, options, opening hours and booking fields), roles (with permissions), users (with attributes, role memberships and external sign-in links), bookings (with history, field answers and payments), blocks, events (with registrations, questions, history and event templates), announcements, email templates (customized templates only), event log. Every kind of stored data SHALL belong to a section.

#### Scenario: Selected sections only
- **WHEN** a backup of the sections resources and roles is created
- **THEN** the backup contains these two sections and no users or bookings

#### Scenario: Email templates section
- **GIVEN** the German "Invitation" template is customized
- **WHEN** a backup of the section email templates is restored on another system
- **THEN** the German "Invitation" template is customized there with the same subject, body and action label

#### Scenario: Event templates in the events section
- **GIVEN** the template "Laser cutter introduction"
- **WHEN** a backup of the section events is restored on another system
- **THEN** the template "Laser cutter introduction" exists there with the same values
