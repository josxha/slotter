# Proposal

## Why

Staff who set up roles, resources, opening hours and events cannot see what another user sees. Checking it needs a second account per role, and users often hold several roles, so one test account per role does not show what a real user sees (issue #88).

## What Changes

- New "view as": a user sees Slotter with the permissions and access of other roles or of another user, without signing out.
  - **View as roles**: pick one or more roles. The view holds exactly these roles plus `Signed-in users`, like a user who holds only them.
  - **View as user**: pick an account. The view shows Slotter as that user sees it, with their roles, bookings, registrations and events.
- Two new permissions, split because viewing as a user shows personal data: "View as roles" and "View as users".
- Only views that do not exceed the viewer's own permissions: every selected role, or the selected user, may hold only permissions the viewer holds (same rule as passing on roles). Only administrators can view as administrators.
- Actions are allowed with the permissions of the view. In a view as user, changes are made in the viewed user's name; events name the viewer as well.
- Account pages of the viewed user (profile, email, password, sign-in methods, two-factor, calendar subscription link, personal data, delete account) are not shown: they would allow a takeover or leak secret links.
- A prominent banner on every page names the view, shows the time left and offers "End view"; the user menu also shows the view. The view ends by "End view", sign-out, after one hour, or as soon as it is no longer allowed (viewer loses the permission, viewed user gains permissions, is deactivated or deleted, a role is deleted).
- Starting and ending a view are recorded in the event log with viewer and viewed user or roles. Viewing does not count as activity of the viewed user.

## Capabilities

### New Capabilities

- `view-as`: rules for viewing Slotter as roles or as a user: permissions, eligibility, actions, hidden account pages, end conditions, events.
- `view-as-ui`: starting a view from the user menu and the user form, the banner, "End view", messages.

### Modified Capabilities

- `user-management`: requests in a view as a user set the last activity of the viewer, not of the viewed user.

## Impact

- `Slotter/Authorization`: effective roles and permissions honour the roles of a view; new permissions `ViewAsRoles`, `ViewAsUsers`.
- Authentication: the sign-in cookie carries the view (viewer, viewed user or roles, expiry); start and end endpoints; validation of the view on each request and circuit revalidation.
- Event recording: viewer added to the details of events recorded in a view.
- Layout (banner, user menu), user form, account pages; resx (en, de); event types.
- Unit, bUnit and acceptance tests; `docs/features/` (roles, users), `docs/get-started/privacy.md` (event log entries).
