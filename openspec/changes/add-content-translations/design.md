## Context

Supported UI languages are `en` and `de` (`LocalizationExtensions.SupportedCultures`); the UI default is fixed to `en`. Accounts have a preferred language and emails are rendered inside a `CultureScope` for the recipient (`EmailCulture`). Names of resources, groups, options and values are unique through a `NormalizedName` column with a unique index. Lists sort and search in memory after loading (`ListRows`). The event log stores name snapshots; booking and event histories store field snapshots. Event blocks store the event name as reason and reference the event (`BlockedTime.EventId`). jsonb columns with value converters already exist (`JsonListConverter`, history field changes). Backups export every mapped column; format version 8.

## Goals / Non-Goals

**Goals:**
- One mechanism for all translatable fields, so booking fields and event questions can follow without a new design.
- Shown text resolved in one place from the current UI culture.

**Non-Goals:**
- Booking fields, event questions, list markers for untranslated content (follow-ups).
- Machine translation.
- More UI languages; the mechanism works for any entry of `SupportedCultures`.

## Decisions

1. **Setting**: `AppOptions.ContentLanguage` (`App:ContentLanguage`, default `en`), checked by `AppOptionsValidator` against `SupportedCultures`. The existing columns (`Name`, `Description`, `Title`, `Text`) hold the content-language value; no data migration.

2. **Storage**: one jsonb column `Translations` per table (not null, default `{}`) (`Resources`, `ResourceGroups`, `ResourceOptions`, `ResourceOptionValues`, `Announcements`, `Events`, `EventTemplates`), mapped as `Dictionary<string, ContentTranslation>` keyed by culture, with a value converter and comparer like the existing jsonb columns. `ContentTranslation` is a record with nullable `Name` and `Description`; announcements map title and text to them. Alternatives: a shared translation table keyed by entity type, id, field and culture (no foreign keys, cascade by hand, harder to load with the entity); a column per field and culture (schema change per language). The jsonb column loads with the entity, is deleted with it, is copied by value and is exported by backups without changes to the backup engine.

3. **Resolving the shown text**: a static `Localized` helper with `Name(entity)` / `Description(entity)` style accessors over an interface `ITranslatable { string Name; string? Description; Dictionary<string, ContentTranslation> Translations }` reads `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName`, returns the translation if present, else the stored value. Pages, `BookingFormat`, `EventFormat`, `ListRows`, the booking calendar, rejection messages and the statistics export call it. Emails already render inside the recipient's `CultureScope`, so they get the recipient's language without further changes. The calendar feed renders inside a `CultureScope` of the owner's preferred culture, else the content language. Event blocks resolve their reason from the referenced event when `EventId` is set (`BlockedTimeQueries`).

4. **Uniqueness**: per supported culture, the shown name (translation, else content-language value) is normalized with `Resource.Normalize` and compared within the same table (values: within the option). Checked in the save transaction, which `WriteLock` serializes, so no unique index on translations is needed. The existing unique index on `NormalizedName` stays and still covers the content language.

5. **Search and sorting**: `ListRows` and the list pages already work in memory; they use the resolved text.

6. **Copies and templates**: `CopyAsNew` methods copy the dictionary. Copy marks use the resx key `CopyName` formatted inside a `CultureScope` of each translation's culture. `EventTemplate` → `Event` copies the dictionary.

7. **Forms**: each form edits a working copy that holds the content-language values and the translations dictionary. A shared component `FormLanguageSelector` (MudBlazor select in the form's header row, one entry per supported culture, the content language marked as default, a warning icon and helper text for cultures with missing translations, error state for cultures with validation errors) sets the form's current culture, passed to the fields as cascading `FormLanguage`. Translatable inputs use a wrapper `TranslatableTextField` that binds to the content-language property in the content culture and to `Translations[culture]` otherwise, shows the content-language value as placeholder/helper text, and marks itself when the translation is missing. Non-translatable inputs ignore the form culture. Option value names in the value panels use the same wrapper. The form shows only one set of inputs, so adding a language adds no inputs. Alternative from the proposal, extra inputs per language: rejected, the form grows with every language.

8. **Validation**: services trim translations, drop empty ones, check length with the field's limit and report problems with a field key that includes the culture (e.g. `Name:de`); the form shows the error at the field when that culture is selected and marks the culture in the selector.

9. **Event log and histories**: unchanged code paths keep writing the stored (content-language) value; history snapshots of bookings keep resolving inside the booking's culture as today.

10. **Booking snapshots**: bookings store the resource name and the option and value names at booking time. They also store the translations of these names (`Bookings.ResourceNameTranslations`, `BookingValues.OptionNameTranslations` and `ValueNameTranslations`, jsonb `Dictionary<string, string>`, default `{}`), so booking lists, details and emails show the snapshot in the language in use (`Localized.Pick`). Alternative: resolve from the current resource; rejected, renaming a resource would change past bookings.

## Risks / Trade-offs

- Uniqueness of translations is enforced by the service only. Accepted: all writes go through the services under `WriteLock`; a restore of a backup with conflicting translations shows both names.
- Every display path must use the resolver; a missed path shows the content-language value. Mitigation: acceptance scenarios for page, email, calendar and rejection message, and a code search for direct `.Name`/`.Description`/`.Title`/`.Text` use in components during review.
- Changing `App:ContentLanguage` later does not move values between columns and translations. Documented in the configuration table.

## Migration Plan

Migration adds the `Translations` columns and the booking snapshot columns with default `{}`. Backup format version 9 exports them; version 8 files restore with no translations. Rollback: drop the columns.

## Open Questions

None.
