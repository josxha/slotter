## Context

Events already restrict access to "all signed-in users" or selected roles. Roles can be deleted; join tables to roles cascade.

## Decisions

- Audience as enum `Everyone`, `SignedIn`, `Roles` plus a join table `AnnouncementRoles`. An explicit enum keeps an announcement for roles hidden when all its roles are deleted, instead of turning it into an announcement for everyone.
- Deleting a role does not check announcements, unlike resources and running events, which block it. Announcements are short-lived notes; blocking role deletion for them would cost more than an announcement that disappears for its former audience.
- Visibility by date (`DateOnly` first and last day, local), not by time: announcements are read on a day basis and the form stays simple.
- Order: pinned first, then by start of visibility (or creation if none) descending, then by id. A numeric priority as in the legacy system was replaced by a pin flag, because only "on top or not" was used.
- "New" mark: visible since at most 7 days (start of visibility, or creation if none). No per-user read status, so no per-user data and no `IUserDeletionParticipant`.
- Plain text with line breaks; no HTML or Markdown, so no sanitizing is needed.
- Rules (visibility, audience, order, validation) live in `AnnouncementRules`, free of EF Core, and are unit-tested.
- Not in the query cache: announcements are read once per home page view. The query loads all rows for signed-in users (only audience "Everyone" for visitors) and leaves visibility and audience to `AnnouncementRules`, so the rule exists once.

## Risks / Trade-offs

- Visitors see announcements with audience "Everyone" on the public home page; the form says so next to the choice.
