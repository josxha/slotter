## Why

Scenario steps run as acceptance tests: each distinct phrasing needs its own step binding. Steps that recur across capabilities (who holds which permission, opening a page, German UI, access denied, sign-in page) are written in many ways, e.g. "a signed-in user without the permission", "a user whose only role has …", "a user with German UI opens …", "the UI culture is German". One intent then needs several bindings.

## What Changes

Cross-cutting steps use these phrasings:

- `"<user>" holds "<permission>"` (also `and "<permission>"`, `but not "<permission>"`), `"<user>" holds no permission`
- `a user who holds "<permission>"`, `a user who holds only "<permission>"`, `a user who holds no permission`, with `but not "<permission>"`
- `"<user>" opens `<path>``, `the user opens `<path>``, `an authorized user opens `<path>`` (holds the permissions the page needs), `a visitor who is not signed in opens `<path>``
- `the UI language is German`
- `the access denied page is shown`, `the sign-in page is shown`, `the navigation has no "<entry>" entry`, `all labels are German`

Pages are named by URL. A step that combines an action with a check, or two checks, is split into separate steps.

Domain steps keep their wording. Behavior does not change; scenario titles stay.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

`access-control`, `account-emails`, `announcements`, `announcements-ui`, `app-layout`, `blocked-time-management-ui`, `booking-attributes`, `booking-calendar`, `booking-ui`, `data-cleanup-ui`, `event-log-ui`, `event-management-ui`, `home-page`, `local-accounts`, `opening-hours-management-ui`, `resource-groups`, `resource-management-ui`, `role-management-ui`, `user-management-ui`: scenario steps reworded, requirement texts unchanged.

## Impact

- Step bindings in `Slotter.AcceptanceTests/Steps` follow the new wording.
- The standard phrasings are listed in the spec rules of `openspec/config.yaml`.
