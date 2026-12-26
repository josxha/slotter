## ADDED Requirements

### Requirement: Translation inputs
The forms of resources, resource groups, options (including their values), announcements, events and event templates SHALL show each translatable field (see content-translations) for the content language and, for every other supported UI language, a translation input. Labels SHALL name the field and, for translations, the language, e.g. "Name (German)". Validation messages SHALL appear at the input of the language they concern.

#### Scenario: German name of a resource
- **GIVEN** the content language is English
- **WHEN** an authorized user opens `/resources/new`
- **AND** the user enters "Laser cutter" as name and "Lasercutter" as "Name (German)" and saves
- **THEN** the resource "Laser cutter" has the German name "Lasercutter"

#### Scenario: Name already used in German
- **GIVEN** the content language is English
- **AND** the resource "Laser cutter" has the German name "Lasercutter"
- **WHEN** an authorized user opens `/resources/new`
- **AND** the user enters "Laser cutter 2" as name and "Lasercutter" as "Name (German)" and saves
- **THEN** an error is shown at "Name (German)"

### Requirement: Missing translations
For every other supported UI language, the form SHALL say which translatable fields have a value in the content language but no translation in that language, or that none is missing.

#### Scenario: Missing German description
- **GIVEN** the content language is English
- **AND** the resource "Laser cutter" has the description "CO2 laser, 60 W", the German name "Lasercutter" and no German description
- **WHEN** an authorized user opens the form of "Laser cutter"
- **THEN** the form says that the German description is missing

#### Scenario: Nothing missing
- **GIVEN** the content language is English
- **AND** the resource group "Printers" has no description and the German name "Drucker"
- **WHEN** an authorized user opens the form of "Printers"
- **THEN** the form says that no German translation is missing

### Requirement: Translations in copies
Copying a resource, option, announcement, event or event template SHALL open the form with the translations of the original; translations of the name or title SHALL carry the copy mark of their language.

#### Scenario: Copy an announcement
- **GIVEN** the content language is English
- **AND** the announcement "Closed on Friday" has the German title "Freitag geschlossen"
- **WHEN** an authorized user copies the announcement
- **THEN** the form shows the title "Closed on Friday (copy)" and "Title (German)" "Freitag geschlossen (Kopie)"
