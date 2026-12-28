# Proposal

## Why

Users build projects with the shared machines, but how they did it is lost or scattered. Others cannot find finished projects, learn from them or document their own variant of a project they rebuilt (issue #103).

## What Changes

- New project pages: title, formatted content with the same editor and formatting rules as the wiki, a visibility ("Public" or "All signed-in users") and a bill of materials (items with name, description, count and web link). No images or file uploads.
- The creator becomes the first member and adds other users as members. All members have the same rights: edit, add and remove members, delete. A page may have no members: when the last member leaves or their account is deleted, the page stays without members and the authors in its history are removed (anonymized).
- "Rebuild": a user creates a project page based on another one. The rebuild starts with a copy of the original's title, content and bill of materials, has its own members and links to the original; the original lists its rebuilds. Rebuilds of rebuilds are allowed. Deleting an original keeps its rebuilds without the link.
- A list of all readable project pages with search by title and content, a filter for the user's own projects, and a mark on rebuilds.
- New permissions "Create projects" (create and rebuild) and "Moderate projects" (edit, delete and change members of every project page). Reading needs no permission.
- A change history: every save of title, content or bill of materials keeps a version with author and time; members view older versions and restore one.
- Concurrent edits by two members are detected.
- Page and member changes are recorded in the event log. Deleting an account removes its memberships; its pages stay.
- New backup section "projects".

Out of scope: images and file uploads, comments, export and print, email to added members, links to resources.

## Capabilities

### New Capabilities
- `projects`: project data, bill of materials, visibility, members and their rights, rebuilds, search, versions, concurrent edits, deletion, projects without members, deleted accounts, logging.
- `projects-ui`: permissions and navigation, project list, project page, form, members, rebuild action, version history, localization.

### Modified Capabilities
- `backups`: new section "projects" and its dependencies.

## Impact

- Builds on the open change `add-wiki` (PR #218): reuses its editor component and HTML sanitizer. That change is merged first.
- New tables for project pages, bill of materials items, members and versions; one EF Core migration.
- New permissions in a new category "Projects", navigation entry, event types, resx strings (en, de).
- Backup format version increases.
- `IUserDeletionParticipant` for memberships and version authors; data inventory in `docs/get-started/privacy.md`.
- New feature page `docs/features/projects.md`; README, `docs/index.md` and `docs/features/index.md` feature lists.
