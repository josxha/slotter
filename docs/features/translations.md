# Translations

Staff enter names and descriptions once in the content language of the instance and can add translations for the other UI languages. Users see the text in the language of their UI and fall back to the content language where a translation is missing. Emails use the language of the recipient; the calendar subscription uses the preferred language of its owner.

![Resource group form in German with the content-language values as hints](../images/screenshots/translations.png){ .screenshot }

## What can be translated

- Resources, resource groups, options and their values: name and description.
- Events and event templates: name and description. Events created from a template and copies keep the translations.
- Announcements: title and text.

Values that users enter, such as answers to booking fields, are not translated.

## Enter translations

The forms of these items have a **Language** selection in the top right corner. It starts in the content language. After switching to another language, the translatable fields show and edit the translation of that language; the content-language value is shown as hint. A field left empty means no translation, so users see the content-language value. Other fields stay as they are. Saving saves all languages together.

The selection marks languages with missing translations, and in such a language the fields without translation are marked. Names must be unique in every language.

## Rules

[Content translations spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-content-translations/specs/content-translations/spec.md), [content translations UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-content-translations/specs/content-translations-ui/spec.md).
