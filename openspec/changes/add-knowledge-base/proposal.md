# Proposal

## Why

Operating instructions, safety rules, checklists and FAQs for resources live outside Slotter, in a separate wiki or in files with their own accounts. Users who book a resource do not find them where they book (issue #101).

## What Changes

- New knowledge base: pages with title, address, formatted content, optional parent page and an audience ("Everyone", "All signed-in users" or "Selected roles"), as for announcements.
- Formatted content: paragraphs, headings, bold, italic, underline, strikethrough, lists, quotes, tables and links. Links may point to other pages of the instance. Other markup is removed when a page is saved. No images or file uploads.
- Pages link to each other; a tree lists all pages the viewer may read; a search finds pages by title and content.
- Every save keeps a version with author and time. Editors view older versions and restore one as a new version.
- A page can be linked to resources. The booking page shows the linked pages of the selected resource.
- New permission "Manage knowledge base" to create, edit, restore and delete pages.
- Page changes are recorded in the event log; authors of deleted accounts are shown as "deleted user".
- New backup section "knowledge base".

Out of scope: images and file uploads, translations of pages, links from events, references from the quiz of issue #66.

## Capabilities

### New Capabilities
- `knowledge-base`: pages, content rules, hierarchy, audience, search, versions, resource links, deletion and logging.
- `knowledge-base-ui`: permission and navigation, page tree and search, page view, edit form, version history, linked pages on the booking page, localization.

### Modified Capabilities
- `backups`: new section "knowledge base" and its dependencies.

## Impact

- New tables for pages, versions and resource links; one EF Core migration.
- Reuses Radzen's HTML editor (decision 052) and HtmlSanitizer with an allowlist for page content; no new dependency.
- Backup format version increases.
- New permission, navigation entry, event types, resx strings (en, de).
- `IUserDeletionParticipant` for version authors; data inventory in `docs/get-started/privacy.md`.
- New feature page `docs/features/knowledge-base.md`; README, `docs/index.md` and `docs/features/index.md` feature lists.
