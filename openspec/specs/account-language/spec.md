# account-language Specification

## Purpose

Defines the preferred language of an account, how it is set, and in which language emails to an account are rendered.

## Requirements

### Requirement: Preferred language
Each account SHALL have a preferred language: one of the supported UI languages, or none. A signed-in user SHALL set it by choosing a language in the language selection (see app-layout). Choosing a language while signed out SHALL NOT change any account. The preferred language SHALL be part of the personal data download.

#### Scenario: Choose a language while signed in
- **GIVEN** "jdoe" has no preferred language
- **WHEN** "jdoe" chooses German in the language selection
- **THEN** the preferred language of "jdoe" is German

#### Scenario: Personal data
- **GIVEN** "jdoe" has the preferred language German
- **WHEN** "jdoe" downloads the personal data
- **THEN** the file contains the preferred language German

### Requirement: Preferred language at sign-in
An account without a preferred language SHALL get the current UI language when it registers, signs in with any login method, or opens a page while still signed in from before. Registering or signing in SHALL NOT change an existing preferred language.

#### Scenario: First sign-in through the directory
- **GIVEN** "ben" has no preferred language
- **AND** the UI language is German
- **WHEN** "ben" signs in with the directory
- **THEN** the preferred language of "ben" is German

#### Scenario: Register
- **GIVEN** the UI language is German
- **WHEN** a user registers as "anna"
- **THEN** the preferred language of "anna" is German

#### Scenario: Remembered session
- **GIVEN** "jdoe" has no preferred language and stays signed in through "remember me"
- **AND** the UI language is German
- **WHEN** "jdoe" opens a page
- **THEN** the preferred language of "jdoe" is German

#### Scenario: Existing preferred language
- **GIVEN** "jdoe" has the preferred language English
- **AND** the UI language is German
- **WHEN** "jdoe" signs in
- **THEN** the preferred language of "jdoe" is English

### Requirement: Email language
Every email to an account SHALL be rendered in the account's preferred language. Without one, it SHALL use the language stored with the booking, registration or waiting-list entry it concerns, else the UI language of the request that caused it, else English. An email sent to many accounts SHALL be rendered for each recipient in that recipient's language.

#### Scenario: Booked by staff with another language
- **GIVEN** "jdoe" has the preferred language English
- **AND** the UI language is German
- **WHEN** "assistant" books "Laser cutter" for "jdoe"
- **THEN** the confirmation to "jdoe" is English

#### Scenario: Announcement in two languages
- **GIVEN** "jdoe" has the preferred language English and "anna" has the preferred language German
- **WHEN** an authorized user creates an announcement for everyone with "Send by email"
- **THEN** "jdoe" receives the email in English and "anna" in German

#### Scenario: Event assigned
- **GIVEN** "assistant" has the preferred language English
- **AND** the UI language is German
- **WHEN** "admin" creates an event with responsible "assistant"
- **THEN** the email to "assistant" is English

#### Scenario: Invitation to an account that never signed in
- **GIVEN** the UI language is German
- **WHEN** an authorized user creates "ben" without a password and sends the invitation
- **THEN** the invitation to "ben" is German

#### Scenario: Booking without preferred language
- **GIVEN** "jdoe" has no preferred language
- **AND** "jdoe" booked "Laser cutter" with German UI
- **WHEN** the reminder is sent
- **THEN** the reminder is German
