## Why

The management lists of resources, blocked times, events, participants and users can only be read in one fixed order. With many entries, finding one means scrolling or changing filters. The legacy system sorts its user and blocked time lists by column header.

## What Changes

- Resource, blocked time, event ("Manage" tab) and participant lists: sort by clicking a column header and a search field over the shown texts.
- User list: sort by user name, full name, email or last activity on the server, across all pages. The existing search stays.
- Short lists (roles, resource groups, options, opening hours) and tables inside forms stay as they are.

Out of scope: server-side sorting of the bookings list and the event log; both are sorted by time and filtered by period.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `resource-management-ui`, `blocked-time-management-ui`, `event-management-ui`, `event-registration-ui`, `user-management-ui`: sorting and search of their lists.

## Impact

- Pages `ResourceList`, `BlockedTimeList`, `EventManageList`, `ParticipantList`, `UserList` use `MudDataGrid`; shared `ListSearchField` and `ListSearch`.
- `UserAdminService.ListAsync` with `UserSort`.
- Resource strings (en, de); decision log; feature docs of resources, blocked times, events, users.
