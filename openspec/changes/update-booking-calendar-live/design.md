## Context

The calendar is a Blazor Server component. Each open page holds a SignalR circuit, so the server can re-render it at any time. Writes go through EF Core contexts in the same process (one SQLite file, one process).

## Decisions

### D1 Push over the circuit instead of polling
A singleton `DataChanges` raises an event with the written entity types after a command without transaction or after the commit of its transaction. `DataChangeInterceptor` detects writes from the SQL text (`INSERT`, `UPDATE`, `DELETE` with table name), as the query cache invalidator did, and maps tables to entity types with the model. The calendar page subscribes before its first await (so a dispose during initialization releases it), filters with `BookingCalendarService.Affects` and reloads 500 ms after the last relevant change, at most 5 s after the first pending one, so that a burst of writes leads to one reload and continuous writes do not postpone it forever. Account writes are not relevant: external sign-ins update the account each time; renamed users appear with the minute refresh. The script reports a selection as slot start times, not indexes, because a reload during the drag can change the shown hours and days. A timer reloads once a minute without changes for the passing time (past shading, ended slots).
Alternatives: polling every 10 s from each page costs one set of queries per page and interval even without changes, and shows changes up to 10 s late. A SignalR hub of its own duplicates the circuit.
Limits: only writes of this process are seen; raw SQL outside EF Core and other processes on the same file are caught by the minute timer. Several instances behind a load balancer are not supported by Slotter anyway (SQLite).

### D2 One change source for cache and calendar
`QueryCacheInvalidator` is an `IDataChangeSubscriber`, created with `DataChanges`, and clears the cache if a cached type was written. Subscribers run before the event handlers and their exceptions fail the write as before; event handlers (pages) are isolated and only logged. `UseQueryCache` adds the change interceptor itself (`UseDataChanges` is idempotent), so a context with the cache always invalidates it. The commit handling exists once; the whole test suite runs with the cache and checks invalidation.

### D3 Skipping closed days
`NextOpenDayAsync(date, step, groups)` loads the shown resources and all their schedules (default and every role), finds the first day with a window in the next 366 days, and queries bookings only for the closed days before it. It returns the first day with a window or a booking. Without such a day the page moves by one day. The same rule decides which days the week view shows.
