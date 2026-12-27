## Context

`ResourceOption` has `Name`, `NormalizedName` (unique index) and `Translations` (jsonb, decision 060) whose entries hold the translated name and description. Bookings snapshot `OptionName` and `OptionNameTranslations`; statistics match option values by `ValueId`, else by `OptionName`. `BookingField` has only `Label` (decision 061); statistics tell fields with the same label apart by owner names. Backup format is 12.

## Goals / Non-Goals

**Goals:**
- Options: internal name plus optional, translatable display name.
- Booking fields: unique internal name beside the label.
- No visible change for users after the update.

**Non-Goals:**
- Allowed values per resource (own change).
- Translatable booking field labels (follow-up of content translations).
- Internal names for groups, templates or resources.

## Decisions

### Display name is optional and falls back to the name
`ResourceOption.DisplayName` (nullable, max 100). `ShownName => DisplayName ?? Name`. `ITranslatable.Name` on options is implemented explicitly as `ShownName`, so `Localized.LocalName` and the translation resolver keep working unchanged.
- Alternative: required display name copied from the name on update. Rejected: every option would carry the same text twice, and "New option" in the resource form would need a second field.

### Translations stay where they are
Entries in `ResourceOption.Translations` keep their `Name` key; it now means the translated shown name. The migration only adds the column; no data is moved. The option form shows the translatable field for the display name; the name field is no longer translatable.

### Uniqueness
- `NormalizedName` stays the unique index; per-language uniqueness of options is removed from `CatalogRules`.
- New resource rule: shown names of assigned options must differ per supported language (content language and each translation, normalized). Error code `OptionShownNameDuplicate` at the options field.
- `BookingField.Name` + `NormalizedName` with unique index, max 100.
- "Any" of a group: options every resource has are matched by option id, as today. Two different options shown as "Material" on two resources of a group are therefore not common and follow the resource choice. Allowed values per resource will cover that case.

### Booking snapshot uses the shown name
`BookingService` writes `OptionName = option.ShownName` and `OptionNameTranslations` from the same translations. Old bookings keep their stored text.

### Statistics
- Option dimensions are grouped by normalized shown name in the content language instead of by option. Values are matched by stored value name (normalized), as `ValueId` differs between the options. Dimension label: `LocalName` of the first option in name order.
- Booking field dimensions are labelled with `BookingField.Name`; the owner suffix logic from decision 061 is removed.

### Migration of field names
The EF migration adds `Name`/`NormalizedName` and fills them in a PL/pgSQL block in `Id` order: trimmed label, cut to 100 characters; a taken name gets " (2)", " (3)" … Then the unique index is created. Like the field merge of decision 061, this needs SQL; EF operations cannot loop over rows.

### Backup format 13
Adds `DisplayName` to options and `Name`/`NormalizedName` to booking fields. Upgrade 12 → 13 sets no display name and names fields like the migration: rows in `Id` order, a taken name gets " (2)", " (3)" … The upgrade keeps the names given while one backup is read, so a backup taken before the update matches the migrated fields on restore.

## Risks / Trade-offs

- [Admins may expect "Material" and "Material (no TPU)" as separate statistics dimensions] → Merge by shown name is stated in the spec; separate dimensions can be added later as a filter if needed.
- [Open PRs 202 and 205 also touch forms, migrations and backup format] → Second to merge renumbers the backup format and the decision and regenerates the migration.

## Migration Plan

Automatic on start (migration + data step). Rollback needs the backup taken before the update (no downgrade).

## Open Questions

- Merge options with the same display name in statistics (chosen) or keep one dimension per option?
