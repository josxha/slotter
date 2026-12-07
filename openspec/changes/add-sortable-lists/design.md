## Context

Lists use `MudTable`. MudBlazor's `MudDataGrid` offers column sorting, a quick filter and server data. The legacy system sorts its user and blocked time lists by column header.

## Decisions

- `MudDataGrid` for lists that can grow long: resources, blocked times, events, participants, users. `MudTable` stays for short lists and tables in forms, where sorting adds nothing.
- Client-side lists load all entries of the chosen filters; sorting and search run in the browser session on these entries. Without a sorted column the service order of the existing requirement applies, so defaults do not change.
- Search: one field per list, case-insensitive substring over the text columns (`ListSearch.Matches`), no per-column filter menus. Period, numbers and fee are not searched; the period filters cover dates. Column filters of the data grid are off to keep the lists simple.
- Search and computed sort keys of each list live in `ListRows`, free of UI code, so they are unit-tested.
- On small screens the data grid shows each row as a card with column labels (default breakpoint `Xs`), like `MudTable` before.
- The lists render all loaded rows. This is fine for hundreds of entries; a pager can be added if "All" periods grow beyond that.
- Users are paged on the server (50 per page), so sorting runs in the query (`UserSort`). Sortable columns are those stored on the account; login method, roles and status are not sortable. Missing values come last in both directions, ties by user name. Name sorts by the shown text "first last". Text keys use the ICU collation `und-x-icu`, so the order ignores case and accents like the client-side lists and does not depend on the database locale.
- Bookings list and event log stay `MudTable`: they are paged on the server and ordered by time within a period filter.
