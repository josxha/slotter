# content-translations-ui Specification

## Purpose

Defines how staff enter and review translations in forms through a language selection.

## Requirements

### Requirement: Form language
The forms of resources, resource groups, options (including their values), announcements, events and event templates SHALL offer a language selection with all supported UI languages, starting with the content language. Switching the language SHALL keep all entered values. Saving SHALL save the values of all languages together.

#### Scenario: Form starts in the content language
- **GIVEN** the content language is English
- **WHEN** an authorized user opens `/resources/new`
- **THEN** the form language is English

### Requirement: Translatable fields in another language
In a language other than the content language, translatable fields (see content-translations) SHALL show and edit the translation of that language, and SHALL show the content-language value as hint. An empty translatable field SHALL mean no translation, so the content-language value applies. Fields that are not translatable SHALL stay as they are. Validation messages SHALL name the language they concern and switching to it SHALL show them at the field.

#### Scenario: Enter a German name
- **GIVEN** the content language is English
- **WHEN** an authorized user opens `/resources/new`
- **AND** the user enters "Laser cutter" as name, switches the form language to German, enters "Lasercutter" as name and saves
- **THEN** the resource "Laser cutter" has the German name "Lasercutter"

#### Scenario: Content-language value as hint
- **GIVEN** the content language is English
- **AND** the resource "Laser cutter" has no German name
- **WHEN** an authorized user opens the form of "Laser cutter" and switches the form language to German
- **THEN** the name field is empty with the hint "Laser cutter"

#### Scenario: Clear a translation
- **GIVEN** the content language is English
- **AND** the resource "Laser cutter" has the German name "Lasercutter"
- **WHEN** an authorized user opens the form of "Laser cutter", switches the form language to German, clears the name and saves
- **THEN** the resource "Laser cutter" has no German name

#### Scenario: Name already used in German
- **GIVEN** the content language is English
- **AND** the resource "Laser cutter" has the German name "Lasercutter"
- **WHEN** an authorized user opens `/resources/new`
- **AND** the user enters "Laser cutter 2" as name, switches the form language to German, enters "Lasercutter" as name and saves
- **THEN** an error naming German is shown at the name

### Requirement: Missing translations
The language selection SHALL mark each language other than the content language in which a translatable field has a content-language value but no translation. In such a language the form SHALL mark these fields.

#### Scenario: Missing German description
- **GIVEN** the content language is English
- **AND** the resource "Laser cutter" has the description "CO2 laser, 60 W", the German name "Lasercutter" and no German description
- **WHEN** an authorized user opens the form of "Laser cutter"
- **THEN** German is marked as having missing translations

#### Scenario: Nothing missing
- **GIVEN** the content language is English
- **AND** the resource group "Printers" has no description and the German name "Drucker"
- **WHEN** an authorized user opens the form of "Printers"
- **THEN** German is not marked as having missing translations

### Requirement: Translations in copies
Copying a resource, option, announcement, event or event template SHALL open the form with the translations of the original; translations of the name or title SHALL carry the copy mark of their language.

#### Scenario: Copy an announcement
- **GIVEN** the content language is English
- **AND** the announcement "Closed on Friday" has the German title "Freitag geschlossen"
- **WHEN** an authorized user copies the announcement and switches the form language to German
- **THEN** the title is "Freitag geschlossen (Kopie)"
