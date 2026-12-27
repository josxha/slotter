## Why

Content that staff enter (resource names, event details, announcements) is stored in one language. Users with the other UI language see mixed pages, and staff who want to reach both groups write both languages into one field ("Laser cutter / Lasercutter"), which makes lists, the calendar and emails hard to read (#129). Accounts now have a preferred language (#142), so emails can also use the recipient's language for this content.

## What Changes

- New setting `App:ContentLanguage`: the language staff enter content in by default (a supported UI language, default `en`). Existing content becomes the value in this language; no translations are created.
- Staff can add an optional translation for every other supported UI language to these fields:
  - resource name and description
  - resource group name and description
  - option name and description, option value name
  - announcement title and text
  - event name and description
  - event template name and description
- Everywhere one of these fields is shown (pages, lists, calendar, block reasons of events, rejection messages, emails, calendar feed, statistics export), Slotter shows the translation for the language in use, else the value in the content language.
- Names that must be unique (resources, groups, options, values of an option) are unique per language, on the names shown in that language.
- Search and sorting use the text shown in the current language.
- Copies and events created from templates take over the translations.
- Forms get a language selection that starts with the content language. In another language, translatable fields edit that language's translation and show the content-language value as hint; clearing a field removes the translation. Other fields stay as they are. Languages and fields with missing translations are marked. This keeps forms the same size for any number of languages.
- Event log entries and stored histories keep the text they were written with.

Not in this change: booking fields and event questions (follow-up), highlighting untranslated content in lists, text that users enter (booking notes, answers; shown as entered). Email templates are already stored per language.

## Capabilities

### New Capabilities
- `content-translations`: content language setting, translatable fields, which text is shown in which language, uniqueness, search and sorting, copies.
- `content-translations-ui`: form language selection in the forms of resources, groups, options, announcements, events and event templates, editing translations, and the marks for missing translations.

### Modified Capabilities
None. Existing requirements name fields such as "the resource name" or "the event name"; `content-translations` defines which language of the field is shown, so their text stays valid.

## Impact

- Data: translations for resources, resource groups, options, option values, announcements, events and event templates (migration, no backfill). Included in backups.
- Code: entities and services of these features (validation, uniqueness, copy, template), a resolver for the shown text used by pages, emails (`BookingEmailSender`, `RegistrationEmailSender`, `EventEmailSender`, `AnnouncementEmailSender`), `CalendarFeedService`, `BookingCalendarService`, statistics export and booking rule messages; forms of the six features; `AppOptions` and its validator.
- Docs: configuration table (`App:ContentLanguage`), a feature section on translations.
