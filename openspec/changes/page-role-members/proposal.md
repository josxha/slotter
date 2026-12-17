## Why

The role form lists all members at once. Roles for basic access can have hundreds of members, so the page gets long and one person is hard to find (#48).

## What Changes

- The member list of a role is sorted by user name, shown 25 per page and filtered by a search over user name, full name and email.
- Removing a member works from the filtered list.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `role-management-ui`: new requirement "Page and search members".

## Impact

- `RoleEdit.razor` member list (server-side paging and search through the role service), new acceptance scenarios, `docs/features/` roles page.
