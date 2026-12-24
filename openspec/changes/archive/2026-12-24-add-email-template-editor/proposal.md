# Proposal

## Why

Email texts are fixed in the application. Operators cannot adapt wording or add information (opening hours, contact, house rules) without a code change and a new release.

## What Changes

- New page to edit the email templates in the web interface, for users with the new permission "Manage email templates".
- Each email type has one template per supported language (English, German): subject, body with formatting, and the label of the action link.
- The body is edited as formatted text (paragraphs, headings, bold, italic, underline, lists, links, quotes). Other markup is removed on save.
- Each template lists its placeholders with a description. Placeholders can be inserted at the cursor. Unknown placeholders and missing required placeholders prevent saving.
- A preview shows the email with example values.
- A customized template can be reset to the default.
- Placeholder names are made consistent across all email types (e.g. `{RecipientName}` instead of `{Name}` in account emails and `{UserName}` in the others).
- The plain-text part of each email is derived from the HTML body.
- Changes and resets are recorded in the event log.
- Backups get a section "email templates".

## Capabilities

### New Capabilities

- `email-templates`: customizable templates per email type and language, placeholders, validation, reset, rendering of customized templates, events.
- `email-templates-ui`: permission, navigation entry and pages to list, edit, preview and reset templates.

### Modified Capabilities

- `backups`: new section "email templates" in "Backup sections".

## Impact

- New table for customized templates and an EF Core migration. Defaults stay in the resource files.
- `EmailTemplateRenderer` reads customized templates first, renders HTML bodies and derives the plain-text part. All senders (account, booking, event, registration, announcement) keep their call sites; placeholder keys are renamed.
- New dependencies: Radzen.Blazor (HTML editor, MIT) and HtmlSanitizer (MIT). See design.md.
- Backup format: new section, format version raised.
- Docs: new feature page, permission list, backup sections.
