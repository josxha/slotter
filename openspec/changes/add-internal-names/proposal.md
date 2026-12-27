# Proposal

## Why

Option names must be unique, and users see them when booking. To offer different value sets under the same name (e.g. "Material" without TPU for one 3D printer), administrators need a second option with a technical name such as "Material (no TPU)", which users then see (#193). Booking field labels are not unique since shared booking fields, so administrators cannot tell fields with the same label apart in lists and forms.

## What Changes

- An option gets an optional **display name**, shown to users, translatable and not unique. Its **name** becomes the internal name: unique, shown only in administration, no longer translatable. Without display name the name is shown to users.
- Existing option name translations become translations of the display name, so users see the same texts as before.
- Copying an option keeps the display name (the name, if there is none), so the copy looks like the original to users; only the name gets "(copy)".
- A resource cannot have two options that users would see with the same display name.
- A booking field gets a required **name**: internal, unique, shown only in administration. Its label stays the text users see. Existing fields get their label as name, made unique with a number.
- Statistics: options with the same display name form one dimension; booking field dimensions are named by the field name instead of the label plus group and resource names.

### Objects checked

Chosen: options and booking fields. They are reused across resources, and the name users see is the one that should repeat.

Not chosen:
- Resource groups and event templates: possible, but no case where the internal name must differ from the shown one; open pull requests change the same forms. Can follow in a later change.
- Resources: users must tell resources apart, so a shared shown name would mislead.
- Option values: unique only within their option; two options already separate them.
- Roles, opening hours, email templates: shown only in administration.
- Event names, announcements: not unique already.

### Not in this change

- Allowed values per resource (second way in #193: select per resource which values of an assigned option it offers). It keeps one option per concept and avoids keeping prices twice, but changes booking checks and "any resource of a group". Proposed as its own change.
- Translations of booking field labels: part of the open follow-up of content translations (booking fields and event questions).

## Capabilities

### New Capabilities

_None._

### Modified Capabilities

- `resource-options`: option data with display name; display name shown to users; one display name per resource; option pages, copy and event log use both names.
- `content-translations`: option display name translatable instead of option name; option names no longer compared per language.
- `booking-fields`: field name; field pages sorted by name; event log names the field name; names of existing fields after the update.
- `resource-management-ui`: booking field choice in resource and group forms by name.
- `usage-statistics`: options with the same display name as one dimension; booking field dimensions named by field name.

## Impact

- Entities `ResourceOption` (new `DisplayName`, translations move to it) and `BookingField` (new `Name`, unique index); migration with data transfer.
- `CatalogRules`, `BookingService` (option snapshot uses the shown name), `UsageStatisticsService`, option and booking field pages, resource and group forms, backup format.
- Docs: `docs/features/` pages for resources and statistics.
- Open pull requests 202, 205 and 211 change the same forms; the one merged later rebases.
