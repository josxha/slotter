## 1. Setting and data

- [ ] 1.1 Add `App:ContentLanguage` to `AppOptions` and `AppOptionsValidator`. Verify: `AppOptionsValidatorTests`.
- [ ] 1.2 Add `ContentTranslation`, `ITranslatable` and the nullable jsonb `Translations` column to resources, groups, options, option values, announcements, events and event templates, with an EF Core migration; backup format version 9. Verify: full `dotnet test Slotter.Tests` (model change), `BackupFormatTests`.
- [ ] 1.3 Add the `Localized` resolver (current UI culture, fallback to the stored value). Verify: `LocalizedTests`.

## 2. Services

- [ ] 2.1 Trim, drop empty and length-check translations in the resource, group, option, announcement, event and event template services; problems keyed by field and culture. Verify: `ResourceServiceTests`, `ResourceGroupServiceTests`, `ResourceOptionServiceTests`, `AnnouncementServiceTests`, `EventServiceTests`, `EventTemplateServiceTests`.
- [ ] 2.2 Check unique names per culture for resources, groups, options and values of an option. Verify: `ResourceServiceTests`, `ResourceGroupServiceTests`, `ResourceOptionServiceTests`.
- [ ] 2.3 Copy translations in `CopyAsNew` (copy mark per culture) and from template to event. Verify: `EventTemplateServiceTests`, entity copy tests.

## 3. Display

- [ ] 3.1 Use the resolver in pages, lists (search, sort), `BookingFormat`, `EventFormat`, booking calendar, rejection messages and event block reasons. Verify: bUnit tests of the changed pages, `BookingServiceTests` (rejection message).
- [ ] 3.2 Calendar feed in the owner's preferred language, else the content language; statistics export in the UI language. Verify: `CalendarFeedServiceTests`, `StatisticsCsvTests`.
- [ ] 3.3 Check that booking, registration, event and announcement emails show translations of the recipient's language. Verify: `BookingEmailTests`, `AnnouncementEmailTests`.

## 4. Forms

- [ ] 4.1 Add `FormLanguageSelector` and `TranslatableTextField` (hint with content-language value, empty = no translation, missing marks); use them in the forms of resources, groups, options (incl. values), announcements, events and event templates; resx en/de. Verify: `TranslatableTextFieldTests` and bUnit tests of the six forms.

## 5. Acceptance tests

- [ ] 5.1 Bind the scenarios of `content-translations` and `content-translations-ui` and list them in `covered-scenarios.txt`. Verify: run these scenarios locally.

## 6. Documentation

- [ ] 6.1 Add `App:ContentLanguage` to the configuration table in `docs/get-started/` (note that changing it later does not move values); describe translations on the feature pages of resources, events and announcements; update README feature list, `docs/index.md` cards and `docs/features/index.md`. Verify: `zensical build --strict`.
- [ ] 6.2 Add decision log entry for translation storage in `docs/development/decisions.md`. Verify: `zensical build --strict`.
