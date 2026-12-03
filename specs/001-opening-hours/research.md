# Research: Manage Opening Hours

## R1 Time representation

- Decision: Windows store start and end as minutes since midnight (0–1440).
- Rationale: `TimeOnly` cannot express 24:00 (FR-005); integers compare and intersect simply.
- Alternatives: `TimeOnly` with special end flag (more cases), `TimeSpan` (no range check).

## R2 Persistence of windows

- Decision: EF Core owned collections (`OwnsMany`) for windows of schedule, seasonal period and
  override; separate tables.
- Rationale: Windows have no identity of their own; the editor replaces them as a whole.
- Alternatives: JSON column (not queryable, weaker validation), one shared table with nullable
  foreign keys (ambiguous ownership).

## R3 Concurrency (FR-020)

- Decision: `int Version` with `[ConcurrencyCheck]`, incremented on every save.
- Rationale: SQLite has no row version type; EF raises `DbUpdateConcurrencyException`.

## R4 Permission until role management exists

- Decision: Policy `ManageOpeningHours`; satisfied by users listed in configuration
  `Authorization:Administrators` (user name, case-insensitive; not the unverified email claim).
- Rationale: No role infrastructure yet; no database seeding needed; role management (separate
  feature) can later map the policy to roles.
- Alternatives: Identity roles with seeding (needs migrated database at startup; Slotter does not
  migrate on startup).

## R5 Warnings for windows outside the parent (FR-012)

- Decision: Base windows are compared with the parent's base weekly hours on the same weekday.
  Seasonal periods and overrides are compared with the parent's effective hours on each date they
  cover; one warning per period weekday or override, with the uncovered times, number of days and
  first/last date.
- Rationale: Base windows have no fixed dates; periods and overrides do, and the parent's hours on
  those dates may come from its own periods or overrides.

## R6 Effective hours algorithm (FR-014)

- Decision: `OpeningHoursCalculator` takes a lookup function; reads load only the schedule and its
  parent chain. Recursion over parents with a visited set.
- Rationale: Pure function, unit-testable without database.

## R7 DbContext in Blazor Server

- Decision: `IDbContextFactory<ApplicationDbContext>` (scoped) in `OpeningHoursService`; one context
  per operation.
- Rationale: A circuit-scoped context is not thread-safe and keeps stale tracking state.
