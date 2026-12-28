# Design

## Context

- Email templates already use `RadzenHtmlEditor` (Radzen.Blazor, MIT) in `Components/Shared/EmailBodyEditor.razor`; its stylesheet and script load only with that component (decision 052). `EmailHtml` sanitizes with HtmlSanitizer and AngleSharp.
- Legal documents render Markdown with Markdig (decision 053).
- Announcements have the same audience model (`AnnouncementAudience`, `AnnouncementRole`).

## Goals / Non-Goals

**Goals:**
- One editor component for formatted text across Slotter.
- Content safe to render without further escaping.

**Non-Goals:**
- Side-by-side diff of versions.
- Full-text index; the expected number of pages is small (hundreds).
- PDF files generated on the server; importing Markdown.

## Decisions

### Editor and storage: Radzen HTML editor, sanitized HTML
Pages are edited with `RadzenHtmlEditor` and stored as sanitized HTML. The toolbar shows undo, redo, format block, bold, italic, underline, strikethrough, lists, link, unlink, remove format, table tools and source. A separate `WikiContentEditor` wraps the editor with the wiki toolbar and reuses the editor texts of `EmailBodyEditor`; the email editor stays unchanged, since its focus handling exists only for placeholder insertion.

Alternatives:
- Markdown with an EasyMDE wrapper (PSC.Blazor.Components.MarkdownEditor, maintained) and Markdig: readable diffs and portable files, but a second editor dependency next to Radzen, and editors would have to learn the syntax, which decision 052 already rejected for email templates.
- Markdown in a plain text field with a preview: no dependency, but no toolbar.
- Toast UI Editor: Markdown and WYSIWYG, but no release from February 2023 to November 2026 and JS interop only.

### Sanitizer
A `WikiHtml` sanitizer shares the configuration pattern of `EmailHtml`: allowlist of the formatting tags plus `table`, `thead`, `tbody`, `tr`, `th`, `td`; attribute `href` only (plus `colspan`, `rowspan` on cells). Links keep absolute `http`, `https`, `mailto` targets and paths starting with exactly one `/`; others keep their text only. Content is sanitized when saved and again when rendered, so a later stricter allowlist applies to stored pages too. Plain text for search is derived with AngleSharp and stored in a column next to the HTML.

### Data model
- `WikiPage`: Id, Title, Address (unique), ParentId (nullable, restrict delete), ResourceId (nullable, only without parent, `ON DELETE SET NULL`), Audience, Content, PlainText, Revision (incremented per save), UpdatedAt.
- `WikiPageRole` (page, role; cascade on role delete).
- `WikiPageVersion`: Id, PageId (cascade), Number, Title, Content, AuthorId (nullable, foreign key to the account with `ON DELETE SET NULL`), CreatedAt. The history shows the author's current name; after the account is deleted it shows "deleted user". No `IUserDeletionParticipant` is needed.
- Title uniqueness ignoring case through a unique index on `NormalizedTitle` (upper-case title, set by the service).

### Readability
`WikiRules.Readable` gets id, parent and audience of all pages once per request and computes readable ids top-down (a page is readable when its audience matches and its parent is readable; a top-level page of a resource also needs a signed-in viewer). The roles come from `PermissionStore`, so a view as roles applies. The navigation entry, tree, search, resource overview and page view use it. Holders of the permission skip the check.

### Search
Case-insensitive `ILIKE` over title and `PlainText`, filtered by readable ids, title hits first. Enough for the expected volume; a PostgreSQL full-text index can be added later without spec change.

### Concurrent edits
The form keeps the page's `Revision`; saving with a different stored value fails with the "changed in the meantime" message. Save and version insert run in one transaction under `WriteLock`.

### Links between pages
Editors paste or type paths such as `/wiki/laser-cutter` in the link dialog. The address can be changed when editing; no redirect is kept, so links to the old address show "page not found" (redirects would need a table of old addresses and its backup data). The page view renders links without changing them; unknown addresses show the "page not found" notice. A page picker in the link dialog is a later improvement.

### Start page and page menu

`/wiki` shows a MudCard per top-level page in a responsive grid: title, `WikiRules.Preview` (the first 200 characters of `PlainText`, cut after a whole word) and at most five child pages, then a "n more" link to the page. The page view puts the content and the tree in a MudGrid (content 9 columns, tree 3 on wide screens; on phones the tree follows the content). It is a `nav` beside the content, not part of the main navigation, which has no submenus. The shown page is bold with `aria-current="page"`. The tree is hidden in print.

### Resource overview pages

Overview pages are not stored: `/wiki/resources/{id}` renders the resource (name and description in the content language, effective settings from `Resource` with its group loaded) and its page tree. A stored page refers to its resource through `ResourceId` only at the top of its branch; deeper pages inherit through the parent chain. The parent field of the form lists pages and resources in one select. Deleting a resource sets `ResourceId` to null, so its pages become top-level pages and keep their content. `resources` is a reserved address because `/wiki/resources/...` is the overview route. Placing pages under resources replaces the earlier many-to-many links and the booking page links; showing a resource's pages on the booking page is a later option.

### Export
- Markdown: ReverseMarkdown (MIT, maintained) converts the sanitized HTML with GitHub-flavoured tables; `u` tags are unwrapped. Wiki links (`/wiki/<address>`) are rewritten before conversion: to `<address>.md` inside the ZIP when the page is exported, else to `App:PublicUrl` + path; without `App:PublicUrl` the path stays as it is. Files are served by minimal API endpoints (`/wiki/{address}/export.md`, `/wiki/export.zip`) that apply the same read check as the pages. The ZIP is flat (addresses are unique), with `index.md` as tree.
- PDF: a print stylesheet hides navigation and actions; "Print" calls `window.print()`. Browsers save PDFs from the print dialog.

Alternatives for PDF: QuestPDF (Community licence is not an open source licence and limited by company revenue), headless Chromium on the server (large image, extra process). Hand-written HTML-to-Markdown conversion with AngleSharp: possible for the small allowlist, but tables and nested lists make it error-prone.

### Backups
New section `Wiki` (pages, roles, resources, versions), format version +1; older backups upgrade with an empty section. Restore orders parents before children.

## Risks / Trade-offs

- [HTML versions are hard to compare] → History shows each version rendered; restore is one click.
- [Radzen editor accessibility depends on the library] → Same component as email templates; toolbar buttons get localized titles and the editor an `aria-label`.
- [Radzen styles leaking into other pages] → Loaded only with the editor component, as in decision 052.
- [Restricted parent hides public children] → Intended: authors place restricted pages in their own branch; documented on the feature page.

## Migration Plan

One EF Core migration adds the tables; no existing data changes. Rollback: revert the migration (drops only the new tables).
