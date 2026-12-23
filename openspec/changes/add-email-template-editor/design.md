# Design

## Context

`EmailTemplateRenderer` builds every email from resx keys `Email_{Type}_Subject`, `_Body`, `_Action` in the current UI culture. Bodies are plain text with blank-line paragraphs and `{Name}` placeholders; the renderer HTML-encodes text and values, appends the action button and URL, and builds the plain-text part in parallel. Senders pass a value dictionary; placeholder names differ between senders (`{Name}` vs `{UserName}` for the recipient). Slotter is MIT-licensed and built by contributors and CI without commercial license keys.

## Goals / Non-Goals

**Goals:**
- One rendering path for default and customized templates.
- Editing in the browser with as little own JavaScript as possible (one caret helper for the subject).
- Safe HTML in stored templates and in the preview.

**Non-Goals:**
- Custom email layout (header, footer, colors, logo) around the body.
- Conditional blocks or loops in templates.
- Sending test emails from the edit page.
- More languages than the UI supports.

## Decisions

### HTML editor: Radzen Blazor `RadzenHtmlEditor`

Requirements: free for an MIT project and its contributors and CI, works with .NET 11 Interactive Server, insert text at the cursor from C#, formatting toolbar, maintained.

| Option | License | Insert at cursor | Notes |
|---|---|---|---|
| **Radzen.Blazor 13.8 `RadzenHtmlEditor`** | MIT | `ExecuteCommandAsync(InsertHtml)` after `RestoreSelectionAsync` | Targets net11.0. Configurable toolbar, custom tools with templates, source view. Needs Radzen theme CSS and script. |
| DevExpress Blazor `DxHtmlEditor` | Commercial | Built-in variables (`DxHtmlEditorVariables`) | Best fit functionally, but every build (contributors, CI) needs a license key; trial builds show watermarks and must not be deployed. Not usable in an open source project. |
| MudExRichTextEditor (Quill) | MIT | No C# API; custom Quill module in JS | MudBlazor look, but pulls in MudBlazor.Extensions and BlazorJS and needs own JavaScript for placeholders. |
| Tizzani.MudBlazor.HtmlEditor (Quill) | MIT | Not offered | Last release 2024, targets up to .NET 9. |
| TinyMCE, CKEditor 5 | GPL or commercial | Merge tags are premium plugins | GPL conflicts with MIT distribution. |
| Syncfusion Rich Text Editor | Commercial / community license | Mail merge built in | License terms exclude many users of an open source project. |

Radzen is used only for the editor. Its theme stylesheet `material-base.css` (the variant without global typography; only `body{margin:0}` is global) is loaded only on the edit page through `HeadContent`, and `Radzen.Blazor.js` by the editor's collocated JavaScript module when the editor first renders, so other pages keep MudBlazor styles alone. The toolbar shows only tools for the allowed formatting (spec: Body formatting) plus undo/redo and source view; image, table, color and font tools are hidden.

### Placeholders as plain text tokens

Placeholders stay `{Name}` text in subject and body HTML. The placeholder list inserts the token with `RestoreSelectionAsync` + `ExecuteCommandAsync(InsertHtml)` in the body, and in the subject at the caret through a small JS module (`selectionStart`/`setRangeText` on the input), because MudBlazor offers no caret API. Alternative: non-editable chips (DevExpress-style) need custom editor JavaScript and a second representation in storage; tokens work the same in subject, body, source view and resx defaults.

### Placeholder catalog in code

`EmailPlaceholders` maps each email type to its placeholders (name, required flag, resx description key `EmailPlaceholder_{Name}`, example value for the preview). Validation, the page list and the preview use it. A unit test checks that every resx default only uses catalog placeholders and contains every required one. Keys are renamed in senders and resx: `Name` (account) and `UserName` (others, display name) → `RecipientName`; `Name` (events) → `EventName`; account `UserName` stays the login name.

### Storage

Table `EmailTemplates` (`Type`, `Culture`, `Subject`, `BodyHtml`, `ActionLabel`, `UpdatedAt`), unique index on (`Type`, `Culture`). Only customized templates are stored; a missing row means default, so new Slotter versions update defaults of uncustomized templates. The backup section "email templates" lists this table; restore matches rows by the unique index (decision 049); the column snapshot test raises the backup format version.

`IEmailTemplateSource` loads the customized template by type and culture with one indexed query per email. No cache: emails are rare compared to page views, and a cache would need invalidation across several instances.

### Rendering

Defaults are converted once to HTML: blank-line paragraphs → `<p>`, single line breaks → `<br>`, text HTML-encoded. Customized bodies are sanitized HTML. The renderer replaces placeholders in the HTML with HTML-encoded values (line breaks → `<br>`), and in the subject with raw values. The plain-text part is derived from the rendered HTML with AngleSharp (dependency of HtmlSanitizer): block elements separated by blank lines, `<li>` as `- ` lines, `<a>` as `text (url)`. The action link and URL are appended as today. Fallback to English stays.

### Sanitizing

`HtmlSanitizer` (mganss, MIT) with an allowlist: `p div br h1 h2 h3 h4 h5 h6 strong b em i u s strike ul ol li blockquote a` (`div` because the editor writes it for line blocks); attribute `href` only on `a`, only absolute URLs with the schemes `http https mailto`, so relative targets and placeholders in a target are removed. Applied on save, and in the renderer before and after the placeholders are filled, so templates restored from a backup are checked too and preview and email are the same. Placeholder values in the subject are collapsed to one line.

### Permission and events

`Permissions.ManageEmailTemplates` in category System. Event types `EmailTemplateChanged`, `EmailTemplateReset` with type and culture.

## Risks / Trade-offs

- [Second component library adds CSS and JS weight] → loaded only on the edit page; pinned version; replaceable behind one Razor component `EmailBodyEditor`.
- [Radzen styles can leak into MudBlazor components on the edit page] → use the `-base` theme, check the page with screenshots in en and de.
- [Own JavaScript for the subject caret] → a few lines, covered by an acceptance scenario.
- [Customized templates miss improvements to defaults] → the list marks customized templates; docs say to reset to get new defaults.
- [Renamed placeholder keys] → only internal resx and sender changes; no stored templates exist yet.

## Migration Plan

New migration adds `EmailTemplates`. No data migration. Rollback: drop the table; emails fall back to defaults.
