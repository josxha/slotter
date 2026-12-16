## Why

A review of all specs found contradictions, missing capabilities and missing configuration keys. A second implementation built from the specs would get these parts wrong or would have to read the code.

## What Changes

- New capability `local-accounts`: registration, password rules, sign-in, two-factor authentication, profile, email and password change, personal data.
- New capability `ldap-sign-in`: configuration, directory sign-in, fallback to local accounts, account sync, events.
- Contradictions fixed:
  - `booking-ui` "After saving" now names the calendar case of "Book for another user".
  - Opening times use 24-hour format in every language (`opening-hours-management-ui`, `app-layout`).
  - `opening-hours` scenario "Overlapping exceptions rejected" now uses a closed exception, consistent with "Exceptions on the same date".
  - `user-management` "Scope of the permission" no longer forbids deleting the own account from the profile.
  - `oidc-sign-in` profile update includes the user name, as the code does.
  - `role-management-ui` names all uses of a role that block its deletion.
- Missing configuration keys: `OpeningHours:TimeZone`, `EventLog:RetentionDays`.
- Implementation wording removed from `email-delivery`, `event-log` and `user-management` (service, exceptions, UTC, Identity, deletion participants, migration date).
- Consistency: permission names as in the catalog; URLs for resource, group, option, role, opening hours and event log pages; "history entry" instead of "entry per event".

Behavior does not change.

## Capabilities

### New Capabilities

- `local-accounts`: self-registration, sign-in with password, two-factor authentication, profile and personal data.
- `ldap-sign-in`: sign-in against an LDAP directory.

### Modified Capabilities

- `access-control`, `app-layout`, `blocked-time-management-ui`, `booking-ui`, `bookings`, `email-delivery`, `event-log`, `event-log-ui`, `event-management-ui`, `event-registration`, `events`, `home-page`, `oidc-sign-in`, `opening-hours`, `opening-hours-management-ui`, `resource-groups`, `resource-management-ui`, `resource-options`, `resources`, `role-management-ui`, `user-attributes`, `user-management`, `user-management-ui`: fixes above.

## Impact

- Specs and `docs/features/sign-in.md`. No code change.
