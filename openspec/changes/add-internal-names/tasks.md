## 1. Model and migration

- [ ] 1.1 Add `ResourceOption.DisplayName` and `ShownName`; implement `ITranslatable.Name` as `ShownName`; copy keeps `DisplayName`
- [ ] 1.2 Add `BookingField.Name`/`NormalizedName` with unique index; copy appends "(copy)" to the name
- [ ] 1.3 EF migration and data step that fills field names from labels with " (2)" suffixes; unit test
- [ ] 1.4 Backup format 11 with upgrade from 10; unit tests

## 2. Rules and services

- [ ] 2.1 `CatalogRules`: drop per-language uniqueness of option names, validate display name length, add `OptionShownNameDuplicate` for resources
- [ ] 2.2 Booking field rules: name required, length, unique
- [ ] 2.3 `BookingService` snapshots the shown name; booking page, details, emails, calendar feed use it
- [ ] 2.4 `UsageStatisticsService`: options grouped by shown name, values by stored value name; field dimensions named by field name
- [ ] 2.5 Event log entries for fields name the field name

## 3. UI

- [ ] 3.1 Option form: name (not translatable) and display name (translatable); option list shows the display name
- [ ] 3.2 Booking field form and list: name field, list sorted by name with label
- [ ] 3.3 Resource and group forms: field choice by name with label; inline "New booking field" asks for the name
- [ ] 3.4 resx entries (en, de): "Display name"/"Bezeichnung", field name, new error messages

## 4. Tests and docs

- [ ] 4.1 Unit and bUnit tests for the changed classes
- [ ] 4.2 Bind the new and changed acceptance scenarios, update `covered-scenarios.txt`
- [ ] 4.3 Decision log entry; docs for resources, booking fields and statistics; screenshots for the PR
