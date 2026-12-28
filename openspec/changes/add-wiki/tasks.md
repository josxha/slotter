# Tasks

## 1. Domain and data

- [x] 1.1 Add entities `WikiPage`, `WikiPageRole`, `WikiPageResource`, `WikiPageVersion` and migration `AddWiki`; verify with `dotnet test Slotter.Tests` in full (model change).
- [x] 1.2 Add `WikiHtml` (sanitize, plain text) and the address rules in `WikiRules` (from title, validation); verify with `WikiHtmlTests` and `WikiRulesTests` (scripts, images, unsafe and relative links, tables, addresses).
- [x] 1.3 Add readability in `WikiRules` (parent rule, deleted roles); verify with `WikiRulesTests`.
- [x] 1.4 Add `WikiService`: create, update (versions only on title or content change, cycle check, concurrency check), restore, delete (rejects pages with children), search, pages of a resource; verify with `WikiServiceTests`.
- [x] 1.5 Record events (created, changed, restored, deleted) with `EventTypes` and resx templates; verify in `WikiServiceTests`.
- [x] 1.6 Version authors of deleted accounts: foreign key with `ON DELETE SET NULL`, shown as "deleted user"; verify in `WikiServiceTests`.

## 2. Permission and UI

- [x] 2.1 Add permission `ManageWiki` (category System, resx en/de); verify with `RoleRulesTests`.
- [x] 2.2 Add `WikiContentEditor` (Radzen editor with table tools); verify with the wiki page tests.
- [x] 2.3 Pages `/wiki` (sections, search, "New page"), `/wiki/{address}` (view, delete), `/wiki/new`, `/wiki/{address}/edit`, `/wiki/{address}/history` (list, view version, restore); verify with `WikiPagesTests`.
- [x] 2.4 Navigation entry "Wiki" among daily entries for readers and editors, also visitors; verify with `WikiServiceTests` and the acceptance tests.
- [x] 2.5 Linked pages on the booking page (selected resource, "any" of a group); verify with `WikiServiceTests` and the acceptance tests. Removed again in 8.2.
- [x] 2.6 All texts in `AppStrings.resx` and `AppStrings.de.resx`; verify with the resx completeness test.

## 3. Export

- [x] 3.1 Add ReverseMarkdown and `WikiExport` (page file, ZIP with `index.md`, link rewriting, readable pages only); verify with `WikiExportTests`.
- [x] 3.2 Endpoints for page and ZIP download with read check, "Download as Markdown", "Print" and "Export wiki" actions, print stylesheet; verify with `WikiEndpointTests` and `WikiPagesTests`.

## 4. Backups

- [x] 4.1 Section `Wiki` with dependencies roles, users, resources; format version 17 with upgrade; verify with `BackupFormatTests` and the acceptance scenario "Wiki section".

## 5. Acceptance tests

- [x] 5.1 Bind the scenarios of `wiki`, `wiki-ui` and the new backups scenario, list them in `covered-scenarios.txt`; run only these locally.

## 6. Documentation

- [x] 6.1 Feature page `docs/features/wiki.md` with screenshots; README feature list, cards on `docs/index.md`, table in `docs/features/index.md`; verify with the strict docs build.
- [x] 6.2 Data inventory in `docs/get-started/privacy.md` (version authors), backup sections in `docs/get-started/backups.md`; decision log entry for the editor and storage choice.
- [x] 6.3 Screenshots of the new pages in the pull request description.

## 7. Feedback on the pull request

- [x] 7.1 Rename the audience "Everyone" to "Public" (enum, resx, specs, steps, docs).
- [x] 7.2 Allow changing the address when editing; verify with `WikiServiceTests` and `WikiPagesTests`.
- [x] 7.3 Start page with a card per top-level page (`WikiService.GetSectionsAsync`, `WikiRules.Preview`); page menu with the tree on the page view; verify with `WikiServiceTests`, `WikiRulesTests` and `WikiPagesTests`.
- [x] 7.4 Bind the changed scenarios, update `covered-scenarios.txt`, screenshots in docs and pull request.

## 8. Wiki integrated with resources

- [ ] 8.1 Replace `WikiPageResource` with `WikiPage.ResourceId` (regenerate the migration, backup format fixture); reserve `resources`; readability needs sign-in for resource pages; deleting a resource makes its pages top-level.
- [ ] 8.2 Resource overview page `/wiki/resources/{id}`, "Resources" card and menu entry, parent select with resources, no wiki links on the booking page; verify with `WikiServiceTests`, `WikiPagesTests`, `BookingWizardTests`.
- [ ] 8.3 Bind the new scenarios, remove the booking page scenario from `covered-scenarios.txt`, docs and screenshots.

## Workflow follow-up

- Draft pull request, AI review, Joscha tries and confirms.
- Archive (`/openspec-archive-change`), update spec links in docs to `openspec/specs/`, mark ready.
