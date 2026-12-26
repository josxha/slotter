# usage-statistics-ui Specification

## Purpose

The statistics page: period and scope selection, table of measures, charts, navigation entry and localization.

## Requirements

### Requirement: Statistics page
Users with "View statistics" SHALL see page `/statistics`. Others SHALL get the access denied page.

#### Scenario: No permission
- **GIVEN** a user who holds every permission but not "View statistics"
- **WHEN** the user opens `/statistics`
- **THEN** the access denied page is shown

#### Scenario: With permission
- **GIVEN** a user who holds only "View statistics"
- **WHEN** the user opens `/statistics`
- **THEN** the statistics for the last 30 days are shown

### Requirement: Select period and scope
The page SHALL offer a from and a to date (default the last 30 days up to today) and a scope: all resources (default), one resource group or one resource. Changing an input SHALL update table and charts. An invalid period SHALL show a message and no statistics.

#### Scenario: Scope group
- **GIVEN** resources in groups "3D printers" and "Wood shop"
- **WHEN** the user selects the scope "3D printers"
- **THEN** the table lists only the resources of "3D printers"

#### Scenario: From after to
- **WHEN** the user sets the from date after the to date
- **THEN** a message "The start date must not be after the end date" is shown

### Requirement: Table of measures
The page SHALL show a table with one row per resource in the scope, grouped by resource group (groups sorted by name, "No group" last, resources by name), with number of bookings, booked hours and revenue. Each group SHALL have a sum row; the table SHALL end with a total row.

#### Scenario: Rows and sums
- **GIVEN** "Prusa MK4" with 3 booked hours and "Bambu X1" with 2 booked hours in group "3D printers"
- **WHEN** the user opens `/statistics`
- **THEN** the table shows "Bambu X1", "Prusa MK4" and a sum row "3D printers" with 5 booked hours

### Requirement: Charts
The page SHALL show charts for the scope: booked hours over time, booked hours per weekday and a breakdown chart with the share of booked hours per value of a dimension the user selects (default: the first option). Each chart SHALL have a title and its values SHALL also be readable as text. Without counted bookings the page SHALL show "No bookings in this period" instead of the charts.

#### Scenario: Breakdown chart
- **GIVEN** bookings of "Prusa MK4" with option "Nozzle" in the period
- **WHEN** the user selects the scope "Prusa MK4" and the breakdown "Nozzle"
- **THEN** a chart "Nozzle" with its values is shown

#### Scenario: No bookings
- **GIVEN** no booking in the period
- **WHEN** the user opens `/statistics`
- **THEN** the message "No bookings in this period" is shown

### Requirement: Filter on the page
The page SHALL offer a filter per dimension with its values as choices and show the active filters, each removable. Changing a filter SHALL update table, charts and export.

#### Scenario: Filter by user attribute
- **GIVEN** bookings by users of "Physics" and "Biology"
- **WHEN** the user filters "Department" by "Physics"
- **THEN** the table counts only bookings by users of "Physics"

### Requirement: Shareable view
Period, scope, filters and selected breakdown SHALL be kept in the page URL. Opening such a URL SHALL show the same view; values that no longer exist SHALL be ignored.

#### Scenario: Open a saved URL
- **GIVEN** the user filtered "Department" by "Physics" for scope "3D printers"
- **WHEN** the user opens the page URL again
- **THEN** scope "3D printers" and filter "Department" = "Physics" are selected

### Requirement: Export button
The page SHALL offer "Export CSV", which downloads the export for the current period, scope and filters (see usage-statistics, "Export counted bookings"). The file name SHALL contain the period.

#### Scenario: Download
- **WHEN** the user exports the statistics from 2026-12-01 to 2026-12-24
- **THEN** a file "statistics-2026-12-01-2026-12-24.csv" is downloaded

### Requirement: Navigation entry
Under the heading "Resources", the navigation SHALL show an entry "Statistics" only to users with "View statistics".

#### Scenario: Entry visible
- **GIVEN** a user who holds only "View statistics"
- **WHEN** the user opens `/`
- **THEN** the "Statistics" entry is shown

#### Scenario: Entry hidden
- **GIVEN** a user who holds every permission but not "View statistics"
- **WHEN** the user opens `/`
- **THEN** the navigation has no "Statistics" entry

### Requirement: Localized statistics page
All texts of the page SHALL be available in English and German. Numbers, dates and amounts SHALL be formatted in the UI language.

#### Scenario: German
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/statistics`
- **THEN** all labels are German
