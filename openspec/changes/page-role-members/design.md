## Context

`RoleEdit.razor` loads all members of the role into a table. The user list already uses a `MudDataGrid` with server data, paging and a search over the same fields.

## Decisions

- **Server-side paging**: the member list becomes a `MudDataGrid` with `ServerData`; a role service query takes search term, skip and take and reuses the user search predicate (full name, umlauts, case-insensitive) of the "add member" search. Alternative: client-side paging of all members → still loads hundreds of rows per render.
- **Page size** 25, fixed (spec).
- After adding or removing a member, the grid reloads its current page.
