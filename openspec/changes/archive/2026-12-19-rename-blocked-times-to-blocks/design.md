## Context

See proposal.md - Why. Behavior does not change. The permission key and the domain code (`BlockedTime`, `BlockedTimeService`, table names) are not visible to users.

## Goals / Non-Goals

**Goals:**
- One term in UI, specs and docs.

**Non-Goals:**
- Renaming code identifiers, database tables, event type constants or the permission key.
- A redirect from `/blocked-times` to `/blocks`.

## Decisions

- **Capabilities are replaced, not modified.** OpenSpec cannot rename a capability. The change adds `blocks` and `block-management-ui` with all requirements and removes all requirements of the old capabilities; `retire_capabilities: true` lets archiving delete the old spec folders. Alternative: keep the old capability names → names and terms disagree.
- **Requirements with renamed scenarios are replaced.** OpenSpec does not allow renaming a scenario inside a MODIFIED requirement, nor the same requirement name in REMOVED and ADDED. Six requirements in booking-calendar, booking-emails and data-cleanup are removed and added under a slightly different name (e.g. "Change and cancellation emails" → "Emails on change and cancellation"). Rules stay; the requirements move to the end of their spec. Alternative: keep the old scenario titles.
- **Permission key `ManageBlockedTimes` stays.** Roles store the key; renaming it needs a data migration and breaks event log entries that name the old key. Only the resx name changes. Acceptance tests resolve a spec permission name ("Manage blocks") through its English UI text instead of deriving the key from the name.
- **Code identifiers stay.** Renaming `BlockedTime*` touches the model, migrations and many files without a visible effect. Alternative: rename in a separate refactoring later.
- **No redirect from the old URL.** The page is used by staff only; navigation is the entry point. Alternative: a redirect route, which would keep a second URL in the spec.

## Risks / Trade-offs

- [Bookmarks to `/blocked-times` break] → Release notes mention the new URL.
- [Code and UI use different terms] → Summaries of `BlockedTime*` types state that the UI calls them blocks.
