## MODIFIED Requirements

### Requirement: Backup sections
A backup SHALL hold one or more of these sections: resources (with groups, options, opening hours and booking fields), roles (with permissions), users (with attributes, role memberships and external sign-in links), budgets, bookings (with history, field answers and payments), blocks, events (with registrations, questions, history and event templates), announcements, email templates (customized templates only), quizzes, event log. Every kind of stored data SHALL belong to a section.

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

#### Scenario: Budgets section
- **GIVEN** the budget "Drone prototype" with members and history
- **WHEN** a backup of the section budgets is restored on another system
- **THEN** "Drone prototype" exists there with the same members and history

#### Scenario: Quizzes section
- **GIVEN** the quiz "Laser safety" drawing from the pool "Laser basics" and an attempt of "jdoe"
- **WHEN** a backup of the section quizzes is restored on another system
- **THEN** "Laser safety", "Laser basics" with its questions and the attempt of "jdoe" exist there

### Requirement: Section dependencies
Selecting a section SHALL also select the sections its records refer to: resources need roles; users need roles; budgets need users; bookings need users, resources and budgets; blocks need resources; events need users, resources, budgets and quizzes; announcements need roles; quizzes need users. This SHALL apply when creating and when restoring.

#### Scenario: Bookings pull in users and resources
- **WHEN** a backup of the section bookings is created
- **THEN** the backup contains the sections bookings, users, resources, budgets and roles

#### Scenario: Events pull in quizzes
- **WHEN** a backup of the section events is created
- **THEN** the backup contains the sections events, quizzes, users, resources, budgets and roles
