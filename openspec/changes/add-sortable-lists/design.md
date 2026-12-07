## Context

Lists use `MudTable`. MudBlazor's `MudDataGrid` offers column sorting, a quick filter and server data. The legacy system sorts its user and blocked time lists by column header (Ist-Spec UC06-R17, UC09-R16).

## Decisions

- `MudDataGrid` for lists that can grow long: resources, blocked times, events, participants, users. `MudTable` stays for short lists and tables in forms, where sorting adds nothing.
- Client-side lists load all entries of the chosen filters; sorting and search run in the browser session on these entries. Without a sorted column the service order of the existing requirement applies, so defaults do not change.
- Search: one field per list, case-insensitive substring over the shown texts (`ListSearch.Matches`), no per-column filter menus. Column filters of the data grid are off to keep the lists simple.
- Users are paged on the server (50 per page), so sorting runs in the query (`UserSort`). Sortable columns are those stored on the account; login method, roles and status are not sortable. Missing values come last in both directions, ties by user name.
- Bookings list and event log stay `MudTable`: they are paged on the server and ordered by time within a period filter.
