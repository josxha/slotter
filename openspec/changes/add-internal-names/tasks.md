## 1. Model and migration

- [x] 1.1 Add `ResourceOption.DisplayName` and `ShownName`; implement `ITranslatable.Name` as `ShownName`; copy keeps `DisplayName`, or uses the name when there is none
- [x] 1.2 Add `BookingField.Name`/`NormalizedName` with unique index; copy appends "(copy)" to the name
- [x] 1.3 EF migration and data step that fills field names from labels with " (2)" suffixes; unit test
- [x] 1.4 Backup format 12 with upgrade from 11; unit tests

## 2. Rules and services

- [x] 2.1 `CatalogRules`: drop per-language uniqueness of option names, validate display name length, add `OptionShownNameDuplicate` for resources
- [x] 2.2 Booking field rules: name required, length, unique
- [x] 2.3 `BookingService` snapshots the shown name; booking page, details, emails, calendar feed use it
- [x] 2.4 `UsageStatisticsService`: options grouped by shown name, values by stored value name; field dimensions named by field name
- [x] 2.5 Event log entries for fields name the field name

## 3. UI

- [x] 3.1 Option form: name (not translatable) and display name (translatable); option list shows the display name
- [x] 3.2 Booking field form and list: name field, list sorted by name with label
- [x] 3.3 Resource and group forms: field choice by name with label; inline "New booking field" asks for the name
- [x] 3.4 resx entries (en, de): "Display name"/"Bezeichnung", field name, new error messages

## 4. Tests and docs

- [x] 4.1 Unit and bUnit tests for the changed classes
- [x] 4.2 Bind the new and changed acceptance scenarios, update `covered-scenarios.txt`
- [x] 4.3 Decision log entry; docs for resources, booking fields and statistics; screenshots for the PR
