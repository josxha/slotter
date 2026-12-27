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

## Decisions

### Editor and storage: Radzen HTML editor, sanitized HTML
Pages are edited with `RadzenHtmlEditor` and stored as sanitized HTML. The toolbar shows undo, redo, format block, bold, italic, underline, strikethrough, lists, link, unlink, remove format, table tools and source. The shared parts of `EmailBodyEditor` (loading the script and stylesheet, labels, focus handling) move into a reusable `FormattedTextEditor`; the email editor keeps its placeholder insertion on top.

Alternatives:
- Markdown with an EasyMDE wrapper (PSC.Blazor.Components.MarkdownEditor, maintained) and Markdig: readable diffs and portable files, but a second editor dependency next to Radzen, and editors would have to learn the syntax, which decision 052 already rejected for email templates.
- Markdown in a plain text field with a preview: no dependency, but no toolbar.
- Toast UI Editor: Markdown and WYSIWYG, but no release from February 2023 to November 2026 and JS interop only.

### Sanitizer
A `KnowledgeBaseHtml` sanitizer shares the configuration pattern of `EmailHtml`: allowlist of the formatting tags plus `table`, `thead`, `tbody`, `tr`, `th`, `td`; attribute `href` only (plus `colspan`, `rowspan` on cells). Links keep absolute `http`, `https`, `mailto` targets and paths starting with exactly one `/`; others keep their text only. Content is sanitized when saved and again when rendered, so a later stricter allowlist applies to stored pages too. Plain text for search is derived with AngleSharp and stored in a column next to the HTML.

### Data model
- `KnowledgeBasePage`: Id, Title, Address (unique), ParentId (nullable, restrict delete), Audience, Content, PlainText, Version (concurrency token, incremented per save), UpdatedAt.
- `KnowledgeBasePageRole` (page, role; cascade on role delete), `KnowledgeBasePageResource` (page, resource; cascade both ways).
- `KnowledgeBasePageVersion`: Id, PageId (cascade), Number, Title, Content, AuthorId (nullable, set null on account deletion via `IUserDeletionParticipant`), AuthorName, CreatedAt. The author name is shown; on account deletion it becomes "deleted user".
- Title uniqueness ignoring case through a unique index on `lower(title)`.

### Readability
`KnowledgeBaseAccess` loads id, parent and audience of all pages once per request and computes readable ids top-down (a page is readable when its audience matches and its parent is readable). The navigation entry, tree, search, booking page links and page view use it. Holders of the permission skip the check.

### Search
Case-insensitive `ILIKE` over title and `PlainText`, filtered by readable ids, title hits first. Enough for the expected volume; a PostgreSQL full-text index can be added later without spec change.

### Concurrent edits
The form keeps the page's `Version`; saving with a different stored value fails with the "changed in the meantime" message. Save and version insert run in one transaction under `WriteLock`.

### Links between pages
Editors paste or type paths such as `/knowledge-base/laser-cutter` in the link dialog. The page view renders links without changing them; unknown addresses show the "page not found" notice. A page picker in the link dialog is a later improvement.

### Backups
New section `KnowledgeBase` (pages, roles, resources, versions), format version +1; older backups upgrade with an empty section. Restore orders parents before children.

## Risks / Trade-offs

- [HTML versions are hard to compare] → History shows each version rendered; restore is one click.
- [Radzen editor accessibility depends on the library] → Same component as email templates; toolbar buttons get localized titles and the editor an `aria-label`.
- [Radzen styles leaking into other pages] → Loaded only with the editor component, as in decision 052.
- [Restricted parent hides public children] → Intended: authors place restricted pages in their own branch; documented on the feature page.

## Migration Plan

One EF Core migration adds the tables; no existing data changes. Rollback: revert the migration (drops only the new tables).
