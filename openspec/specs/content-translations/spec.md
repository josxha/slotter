# content-translations Specification

## Purpose

Defines the content language, the optional translations of content that staff enter, and which text Slotter shows, searches, sorts and sends in each language.

## Requirements

### Requirement: Content language
The setting `App:ContentLanguage` SHALL name the content language: the language of the values staff enter in translatable fields without choosing a language. It SHALL be a supported UI language (default `en`). Startup SHALL fail with a message naming `App:ContentLanguage` when it is not a supported UI language. Existing values SHALL be values in the content language.

#### Scenario: Unsupported content language
- **GIVEN** the setting `App:ContentLanguage` is `fr`
- **WHEN** the application starts
- **THEN** startup fails with a message naming `App:ContentLanguage`

### Requirement: Translatable fields
These fields SHALL be translatable: name and description of resources and resource groups; display name and description of options; name of option values; title and text of announcements; name and description of events and event templates. Each SHALL keep its value in the content language with its current rules. Each MAY have one translation per other supported UI language, with the same length limit; a translation that is empty after trimming SHALL be no translation.

#### Scenario: Add a German translation
- **GIVEN** the content language is English
- **WHEN** an authorized user saves the resource "Laser cutter" with the German name "Lasercutter"
- **THEN** the resource "Laser cutter" has the German name "Lasercutter"

#### Scenario: Translation too long
- **WHEN** an authorized user saves an announcement with a German title of 201 characters
- **THEN** the save is rejected with a message at the German title

#### Scenario: Translation of a required field without value
- **WHEN** an authorized user saves an event with an empty name and the German name "Einführung"
- **THEN** the save is rejected with a message at the name

### Requirement: Shown language
Wherever a translatable field is shown, Slotter SHALL show its translation for the language in use, else its value in the content language. The language in use SHALL be the UI language on pages and in exports, the email language for emails (see account-language, "Email language"), and the owner's preferred language, else the content language, in the calendar feed. This SHALL include block reasons and rejection messages that name an event.

#### Scenario: Translated event page
- **GIVEN** the content language is English
- **AND** the event "Laser cutter introduction" has the German name "Einführung Lasercutter"
- **AND** the UI language is German
- **WHEN** "jdoe" opens the event
- **THEN** the event is shown as "Einführung Lasercutter"

#### Scenario: Fallback to the content language
- **GIVEN** the content language is English
- **AND** the resource "Laser cutter" has no German name
- **AND** the UI language is German
- **WHEN** "jdoe" opens the resource selection
- **THEN** the resource is shown as "Laser cutter"

#### Scenario: Email in the recipient's language
- **GIVEN** the content language is German
- **AND** the resource "Lasercutter" has the English name "Laser cutter"
- **AND** "jdoe" has the preferred language English
- **WHEN** "jdoe" books "Lasercutter"
- **THEN** the confirmation to "jdoe" names "Laser cutter"

#### Scenario: Blocked by a translated event
- **GIVEN** the content language is English
- **AND** an event "3D printing workshop" with the German name "3D-Druck-Workshop" blocks all instances of "Prusa MK4" Monday 14:00–17:00
- **AND** the UI language is German
- **WHEN** "jdoe" books "Prusa MK4" Monday 15:00–16:00
- **THEN** the rejection names "3D-Druck-Workshop"

### Requirement: Stored texts keep their language
Event log entries SHALL name translatable content by its value in the content language at the time of the entry. History entries of bookings and events SHALL keep the text they were written with.

#### Scenario: Event log entry
- **GIVEN** the content language is English
- **AND** the UI language is German
- **WHEN** an authorized user saves the resource "Laser cutter" with the German name "Lasercutter"
- **THEN** the event log contains "resource created" naming "Laser cutter"

### Requirement: Unique names per language
Names of resources, of resource groups and of the values of one option SHALL be unique in every supported language, compared case-insensitively after trimming on the name shown in that language. A save that breaks this SHALL be rejected with the message that the name is already used, at the name of that language. Option names SHALL be unique only as stored (see resource-options, "Option data"); display names of options need not be unique.

#### Scenario: Translation equals another name
- **GIVEN** the content language is English
- **AND** the resource "Laser cutter" has the German name "Lasercutter"
- **WHEN** an authorized user saves the resource "Laser cutter 2" with the German name "lasercutter"
- **THEN** the save is rejected with the message that the name is already used at the German name

#### Scenario: Translation equals a name without translation
- **GIVEN** the content language is English
- **AND** the resource "Plotter" has no German name
- **WHEN** an authorized user saves the resource "Cutting plotter" with the German name "Plotter"
- **THEN** the save is rejected with the message that the name is already used at the German name

### Requirement: Search and sorting in the language in use
Searching and sorting by a translatable field SHALL use the text shown in the current UI language.

#### Scenario: Search a German name
- **GIVEN** the content language is English
- **AND** the resource "Laser cutter" has the German name "Lasercutter"
- **AND** the UI language is German
- **WHEN** an authorized user searches the resource list for "lasercut"
- **THEN** the list shows "Lasercutter"

### Requirement: Copies and templates keep translations
Copying a resource, option, announcement, event or event template SHALL copy the translations. Where a copy changes the name or title (e.g. "(copy)"), each translation SHALL get the same change in its language. An event created from a template SHALL get the template's translations.

#### Scenario: Event from a template
- **GIVEN** the template "Laser cutter introduction" has the German name "Einführung Lasercutter"
- **WHEN** an authorized user creates an event from the template
- **THEN** the event has the German name "Einführung Lasercutter"

### Requirement: Translations of option display names
Translations of an option's display name SHALL also apply where the option is shown by its name because it has no display name (see resource-options, "Shown option name"). On update, translations of option names SHALL become translations of the display name.

#### Scenario: Translated display name of an option
- **GIVEN** the content language is English
- **AND** the option "Material (no TPU)" has the display name "Material" and the German display name "Werkstoff"
- **AND** "Prusa MK4" uses the option
- **AND** the UI language is German
- **WHEN** "jdoe" selects "Prusa MK4" on the booking page
- **THEN** the option is shown as "Werkstoff"

#### Scenario: Former name translations
- **GIVEN** before the update, the option "Material" had the German name "Werkstoff"
- **WHEN** Slotter is updated
- **THEN** "Material" has no display name and the German display name "Werkstoff"
