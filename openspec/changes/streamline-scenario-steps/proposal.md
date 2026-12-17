## Why

Scenario steps run as acceptance tests: each distinct phrasing needs its own step binding. Steps that recur across capabilities (who holds which permission, opening a page, German UI, access denied, sign-in page) are written in many ways, e.g. "a signed-in user without the permission", "a user whose only role has …", "a user with German UI opens …", "the UI culture is German". One intent then needs several bindings.

## What Changes

Cross-cutting steps use the phrasings listed in the spec rules of `openspec/config.yaml`:

- Permissions: `"jdoe" holds "…"` (`and`, `but not`), `"jdoe" holds no permission`, `a user who holds "…"`, `a user who holds only "…"`, `a user who holds every permission but not "…"`, `a user who holds no permission`.
- Pages by URL: `"jdoe" opens `/book``, `the user opens `/book`` (or several URLs), `an authorized user opens `/book``, `a visitor who is not signed in opens `/book``.
- `the UI language is German`, `all labels are German`, `the access denied page is shown`, `the sign-in page is shown`, `the navigation has no "…" entry`.
- A step that combines an action with a check, or two checks, is split. A date in an action becomes a step `today is <date>`.

Kept on purpose: domain steps, steps about role membership (e.g. "a member of Administrator", "the only role with …"), and actions that are not opening a page (e.g. opening the user menu).

Requirement texts, scenario titles and app behavior do not change. Preconditions are stated more exactly in some scenarios: "without "X"" becomes "holds every permission but not "X"", and the announcement visibility scenarios use a visitor, who sees announcements for everyone.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

`access-control`, `account-emails`, `announcements`, `announcements-ui`, `app-layout`, `blocked-time-management-ui`, `booking-attributes`, `booking-calendar`, `booking-ui`, `data-cleanup-ui`, `event-log-ui`, `event-management-ui`, `event-registration-ui`, `home-page`, `local-accounts`, `opening-hours-management-ui`, `resource-groups`, `resource-management-ui`, `role-management-ui`, `user-attributes`, `user-management-ui`: scenario steps reworded, requirement texts unchanged.

## Impact

- Step bindings in `Slotter.AcceptanceTests/Steps` follow the new wording.
- The standard phrasings are listed in the spec rules of `openspec/config.yaml`.
