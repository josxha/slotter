# Design

## Context

- The open change `add-wiki` adds `WikiContentEditor` (Radzen HTML editor) and the `WikiHtml` sanitizer with plain-text extraction. Project pages use the same formatting rules, so they reuse both.
- Budgets (#61) already model members with equal rights and an owner; the name "project" was kept free for this feature.
- `Signed-in users` starts without permissions; operators grant "Create projects" to it to let every user create projects.

## Goals / Non-Goals

**Goals:**
- One editor and one sanitizer for formatted text across the wiki and projects.
- Equal rights for all members, no owner field.

**Non-Goals:**
- Diff between versions, real-time co-editing.
- Prices, suppliers or stock in the bill of materials.
- Full-text index; expected volume is small (hundreds of pages).

## Decisions

### Shared formatted-text components
Projects use `WikiContentEditor` and `WikiHtml` of the wiki as they are. Alternative: a copy per feature; rejected because the allowlist must stay identical (the spec refers to the wiki's formatting rules). Renaming them to neutral names is left for a later refactoring, so this change does not conflict with the open wiki change.

### Data model
- `Project`: Id, Title, Content, PlainText, Visibility (`Public`, `SignedIn`), OriginalId (nullable, foreign key to `Project` with `ON DELETE SET NULL`), Revision, CreatedAt, UpdatedAt.
- `ProjectMember`: ProjectId (cascade), UserId (cascade on account delete), AddedAt; key (ProjectId, UserId).
- `ProjectItem` (bill of materials): Id, ProjectId (cascade), Position, Name, Description, Count, Url. Saving replaces the items of the project.
- `ProjectVersion`: Id, ProjectId (cascade), Number, Title, Content, Items (jsonb snapshot of the items), AuthorId (nullable, `ON DELETE SET NULL`), CreatedAt; as `WikiPageVersion`. The history shows the author's current name, "anonymous" when `AuthorId` is null. Removing the last member sets `AuthorId` of all versions to null in the same transaction (not reversible); while members remain, a member who leaves stays visible as author.
- Addresses use the numeric id (`/projects/{id}`); titles are not unique, so no slug.

### Rights
`ProjectRules.CanEdit(project, userId, permissions)` = member or "Moderate projects"; `CanRead` = public, or signed in, or member, or moderator. Rules stay free of EF Core and are unit-tested. Services check them again on every write.

### Rebuild
`/projects/{id}/rebuild` opens the form with title, content and items of the original; visibility starts at the default (all signed-in users), so a rebuild becomes public only when its creator chooses it; saving creates a new project with `OriginalId` and the creator as member in one transaction. Rebuilds of rebuilds keep only the direct original.

### Projects without members and account deletion
Members are only rows in `ProjectMember`; a project without rows shows no members. `ProjectDeletionParticipant` removes the memberships of a deleted account (the foreign key clears its authorship of versions) and removes all version authors of projects left without members. The event log keeps the user names it recorded, as for other features. Deleting a project sets `OriginalId` of its rebuilds to null through the foreign key.

### Content template

The template is HTML in the resx key `Project_ContentTemplate` (en, de), read in the UI culture of the creator when the new-project form opens. It is ordinary content: nothing marks it as template, and an unchanged template is saved like any other text.

### Search and list
Case-insensitive `ILIKE` over title and `PlainText`, filtered by readability, ordered by `UpdatedAt` descending, optionally limited to the projects of one member. The list shows a card per project in a `MudGrid` (room for an image later). The list loads all matching projects without paging; enough for a few hundred projects.

### Concurrent edits
The form keeps `Revision`; saving with a different stored value fails with the "changed in the meantime" message, as for wiki pages. Member changes from the form are saved with it, in the same transaction, and apply the member rules (no deactivated accounts, last member removed → authors removed); they add no version. Member changes alone do not change `Revision`. Save, restore and version insert run in one transaction under `WriteLock`.

### Permissions
New category `Projects` with `CreateProjects` and `ModerateProjects`. Reading needs no policy (there is no fallback policy); the pages check visibility through the service.

### Backups
New section `Projects` (projects, items, members, versions), depends on users; format version +1, older backups upgrade with an empty section. Restore inserts projects before setting `OriginalId`.

## Risks / Trade-offs

- [Projects without members can only be changed by moderators] → Intended; moderators can add a member again.
- [Members can remove each other] → Intended by the issue (equal rights); every member change is logged, and moderators can restore members.
- [Copied content diverges silently from the original] → Intended; the rebuild links to the original.
- [Backups delta written on top of `add-wiki`] → `add-wiki` is archived first; the delta of this change already includes the wiki section.

## Migration Plan

One EF Core migration adds the four tables (projects, items, members, versions); no existing data changes. Rollback: revert the migration.
