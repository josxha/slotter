# Tasks

## 1. Placeholder catalog and renamed keys

- [x] 1.1 Add `EmailPlaceholders` (type → placeholders with required flag, description key, example value) and rename sender value keys (`RecipientName`, `EventName`) and resx defaults (en, de); verify with `EmailPlaceholdersTests` (every default uses only catalog placeholders and contains required ones) and the existing sender tests
- [x] 1.2 Add resx keys for email type names, descriptions and placeholder descriptions (en, de); verify with the resx completeness test

## 2. Storage and rendering

- [x] 2.1 Add `EmailTemplate` entity, unique index (Type, Culture), migration `AddEmailTemplates`; verify with `dotnet test Slotter.Tests` (full run: model change)
- [x] 2.2 Add `HtmlSanitizer` with the allowlist and `EmailTemplateService` (get, save with sanitizing and placeholder validation, reset, events `EmailTemplateChanged`/`EmailTemplateReset`); verify with `EmailTemplateServiceTests` (script removed, `javascript:` link removed, unknown and missing required placeholder rejected, reset, events)
- [x] 2.3 Change `EmailTemplateRenderer` to use the customized template if present, render default bodies as HTML, insert encoded values and derive the plain-text part; verify with `EmailTemplateRendererTests` (customized used, other language default, markup in value shown as text, line breaks, link in plain text, custom action label)
- [x] 2.4 Add the backup section "email templates" and raise the format version; verify with the backup column snapshot test and a restore test in `BackupServiceTests`

## 3. Pages

- [x] 3.1 Add `Permissions.ManageEmailTemplates` (category System, resx name and description) and the navigation entry; verify with `RoleRulesTests` (catalog) and `EmailTemplateAccessTests` (access and navigation)
- [x] 3.2 Add Radzen.Blazor, the `EmailBodyEditor` component (restricted toolbar, theme CSS and script only on the edit page) and the subject caret helper
- [x] 3.3 Add `/email-templates` (groups, default/customized per language, email disabled hint) with bUnit tests
- [x] 3.4 Add `/email-templates/{type}` (language, subject, body, action label, placeholder list with insert, preview, save, reset with confirmation, confirmation on language switch with unsaved changes, field errors) with bUnit tests
- [x] 3.5 Bind the acceptance scenarios of `email-templates`, `email-templates-ui` and the new backups scenario, list them in `covered-scenarios.txt`; run only these locally

## 4. Documentation

- [x] 4.1 Add `docs/features/email-templates.md` with screenshots, update `docs/features/index.md`, `docs/index.md`, README feature list, the permission list and backup sections in the docs; verify with `zensical build --strict`
- [x] 4.2 Add decision 052 (HTML editor and template storage) to `docs/development/decisions.md`, linking this design

## Workflow follow-up

- Draft pull request with screenshots (en, de), AI review and fixes, offer to try the pull request.
- After the person confirms: archive the change (`/openspec-archive-change`), update spec links in docs, mark ready.
