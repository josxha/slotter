# Tasks

## 1. Domain and data

- [ ] 1.1 Add entities `KnowledgeBasePage`, `KnowledgeBasePageRole`, `KnowledgeBasePageResource`, `KnowledgeBasePageVersion` and migration `AddKnowledgeBase`; verify with `dotnet test Slotter.Tests` in full (model change).
- [ ] 1.2 Add `KnowledgeBaseHtml` (sanitize, plain text) and `PageAddress` (from title, validation); verify with `KnowledgeBaseHtmlTests` and `PageAddressTests` (scripts, images, unsafe and relative links, tables, addresses).
- [ ] 1.3 Add `KnowledgeBaseAccess` (readable pages incl. parent rule, deleted roles); verify with `KnowledgeBaseAccessTests`.
- [ ] 1.4 Add `KnowledgeBaseService`: create, update (versions only on title or content change, cycle check, concurrency check), restore, delete (rejects pages with children), search, pages of a resource; verify with `KnowledgeBaseServiceTests`.
- [ ] 1.5 Record events (created, changed, restored, deleted) with `EventTypes` and resx templates; verify in `KnowledgeBaseServiceTests`.
- [ ] 1.6 Add `IUserDeletionParticipant` for version authors; verify with `KnowledgeBaseUserDeletionTests`.

## 2. Permission and UI

- [ ] 2.1 Add permission `ManageKnowledgeBase` (category System, resx en/de); verify with `PermissionsTests`.
- [ ] 2.2 Extract `FormattedTextEditor` from `EmailBodyEditor` and keep the email editor on top of it; verify with the existing email template page tests.
- [ ] 2.3 Pages `/knowledge-base` (tree, search, "New page"), `/knowledge-base/{address}` (view, delete), `/knowledge-base/new`, `/knowledge-base/{address}/edit`, `/knowledge-base/{address}/history` (list, view version, restore); verify with bUnit tests per page.
- [ ] 2.4 Navigation entry "Knowledge base" among daily entries for readers and editors, also visitors; verify with `NavMenuTests`.
- [ ] 2.5 Linked pages on the booking page (selected resource, "any" of a group); verify with the booking page bUnit tests.
- [ ] 2.6 All texts in `AppStrings.resx` and `AppStrings.de.resx`; verify with the resx completeness test.

## 3. Backups

- [ ] 3.1 Section `KnowledgeBase` with dependencies roles, users, resources; format version +1 with upgrade; verify with `BackupServiceTests` round trip and upgrade test.

## 4. Acceptance tests

- [ ] 4.1 Bind the scenarios of `knowledge-base`, `knowledge-base-ui` and the new backups scenario, list them in `covered-scenarios.txt`; run only these locally.

## 5. Documentation

- [ ] 5.1 Feature page `docs/features/knowledge-base.md` with screenshots; README feature list, cards on `docs/index.md`, table in `docs/features/index.md`; verify with the strict docs build.
- [ ] 5.2 Data inventory in `docs/get-started/privacy.md` (version authors), backup sections in `docs/get-started/backups.md`; decision log entry for the editor and storage choice.
- [ ] 5.3 Screenshots of the new pages in the pull request description.

## Workflow follow-up

- Draft pull request, AI review, Joscha tries and confirms.
- Archive (`/openspec-archive-change`), update spec links in docs to `openspec/specs/`, mark ready.
