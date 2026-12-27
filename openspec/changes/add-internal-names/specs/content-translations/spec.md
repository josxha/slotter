## MODIFIED Requirements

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

## ADDED Requirements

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
