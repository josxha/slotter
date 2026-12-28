# Architecture

Architecture documentation of Slotter along the [arc42](https://arc42.org) template. Behavior is specified in [`openspec/specs/`](https://github.com/josxha/slotter/tree/main/openspec/specs), technical decisions in the [decision log](decisions.md). This page links there instead of repeating them.

## 1. Introduction and Goals

### 1.1 Requirements Overview

Slotter manages shared resources such as machines and rooms: opening hours, booking, blocks, events with registration, roles and permissions, accounts and data cleanup. Overview: [features](../features/index.md). Exact rules: specs.

### 1.2 Quality Goals

| Priority | Goal | Meaning |
|---|---|---|
| 1 | Correctness | Booking rules and capacity hold under concurrent requests; no double booking of an instance. |
| 2 | Maintainability | Behavior is specified, tested and changeable by contributors with little experience ([contributing](index.md)). |
| 3 | Usability | Occasional users book without instructions; English and German UI. |
| 4 | Data protection | Personal data is visible only with permission and can be anonymized or deleted. |
| 5 | Operability | One container and one PostgreSQL database; configuration by environment variables. |

### 1.3 Stakeholders

| Stakeholder | Expectation |
|---|---|
| Users who book | Find free times and book quickly. |
| Staff and administrators | Manage resources, opening hours, events, roles and accounts. |
| Operators | Install, configure, update and back up with standard tools. |

## 2. Constraints

- .NET 11, ASP.NET Core, Blazor, PostgreSQL ([decision 001](decisions.md#001-blazor-web-app-with-interactive-server-rendering), [decision 035](decisions.md#035-postgresql-instead-of-sqlite)).
- Delivered as Docker image; open source under the MIT license.
- Code, docs and specs in English; UI in English and German.
- Spec-driven development with OpenSpec.

## 3. Context and Scope

### 3.1 Business Context

```mermaid
flowchart LR
    users([Users, staff, administrators]) -- browser --> slotter[Slotter]
    slotter -- sign-in, profile --> ldap[(LDAP directory)]
    slotter -- sign-in, claims --> oidc[OpenID Connect provider]
    slotter -- emails --> mail[Mail server]
```

| Partner | Exchange |
|---|---|
| Users, staff, administrators | Use Slotter in the browser. |
| Directory (LDAP, optional) | Sign-in and profile data. |
| OpenID Connect provider (optional) | Sign-in and profile claims. |
| Mail server (optional) | Account, booking and event emails. |

### 3.2 Technical Context

| Interface | Technology |
|---|---|
| Browser | HTTPS through a reverse proxy to port 8080; Blazor circuit over WebSocket. |
| PostgreSQL | Npgsql over TCP. |
| LDAP | LDAP or LDAPS. |
| OpenID Connect | Authorization code flow, redirect URI `/signin-oidc`. |
| Mail | SMTP. |

Configuration: [Configuration](../get-started/configuration.md).

## 4. Solution Strategy

- One server process renders the UI (Blazor Interactive Server; account pages static) and holds all logic; no separate API.
- Domain rules are plain classes without EF Core or UI code, so unit tests cover them.
- Writes run in transactions serialized by an advisory lock; checks and save happen in one transaction.
- Behavior is specified in OpenSpec and covered by tests that run against PostgreSQL.

## 5. Building Block View

Modules in `Slotter/`:

| Building block | Folder | Responsibility |
|---|---|---|
| Authentication | `Authentication/` | Local, LDAP and OIDC sign-in, profile sync |
| Authorization | `Authorization/` | Permission catalog, permission checks, roles |
| Users | `Users/` | Account administration, user attributes, account activity, deletion participants |
| Opening hours | `OpeningHours/` | Schedules with parents and exceptions, effective hours |
| Resources | `Bookables/` | Resources, groups, options, booking access, booking rules |
| Bookings | `Bookings/` | Booking, conflicts, prices, history, reminders, calendar layout |
| Blocks | `BlockedTimes/` | Blocked resources, members and instances and their conflicts (code name: blocked time) |
| Events | `Events/` | Events, their bookings and blocks, registration |
| Announcements | `Announcements/` | Announcements on the home page |
| Home | `Home/` | Home page agenda |
| Data cleanup | `DataCleanup/` | Anonymize or delete old data |
| Backups | `Backups/` | Backup files, schedule, restore, maintenance mode, command line ([decision 049](decisions.md#049-logical-backups-as-versioned-ndjson-sections)) |
| Event log | `EventLog/` | Business events, retention |
| History | `History/` | Field snapshots and diffs for change histories |
| Email | `Email/` | Templates and SMTP delivery |
| Configuration, localization | `Configuration/`, `Localization/`, `Resources/` | Options, currency format, culture selection, UI strings |
| Data | `Data/` | `ApplicationDbContext`, migrations, write lock, query cache, change notifications |
| UI | `Components/` | Pages, layout, shared components |

## 6. Runtime View

Booking:

```mermaid
sequenceDiagram
    actor U as User
    participant P as Booking page
    participant B as BookingService
    participant DB as PostgreSQL
    participant M as Mail server
    U->>P: Save booking
    P->>B: Create
    B->>DB: Begin transaction, take write lock
    B->>DB: Check rules, opening hours, free instances
    B->>DB: Save booking, commit
    B->>DB: Record event
    B->>M: Send confirmation
    B-->>P: Result
    P-->>U: Booking details
```

| Scenario | Flow |
|---|---|
| Booking | Page calls `BookingService`; it takes the write lock, checks rules, opening hours and free instances, saves, records the event, sends the confirmation email. |
| Live calendar | After a commit, `DataChanges` notifies open calendars in the same process; they reload ([decision 031](decisions.md#031-live-calendar-updates-over-the-blazor-circuit)). |
| Background work | Hosted services send booking reminders, delete expired event log entries and run scheduled backups. |
| Startup | Migrations run before the app accepts requests ([decision 015](decisions.md#015-apply-migrations-at-startup)). |

## 7. Deployment View

```mermaid
flowchart LR
    browser([Browser]) -- HTTPS --> proxy[Reverse proxy, TLS]
    subgraph host[Docker host]
        proxy -- HTTP, WebSocket :8080 --> app[Container ghcr.io/josxha/slotter]
        app --- vol[(Volume /app/Data: technical log, backups)]
        app -- TCP 5432 --> db[(PostgreSQL)]
    end
    app -. optional .-> ldap[(LDAP)]
    app -. optional .-> oidc[OIDC provider]
    app -. optional .-> mail[SMTP server]
```

- Container `ghcr.io/josxha/slotter` (port 8080) and a PostgreSQL database.
- Volume `/app/Data` for the technical log and stored backups.
- Reverse proxy terminates TLS.

Setup, update and backup: [Get started](../get-started/index.md).

## 8. Crosscutting Concepts

| Concept | Where |
|---|---|
| Permissions | Policies per permission, roles hold permissions ([decision 014](decisions.md#014-role-based-access-control)). |
| Concurrency | `WriteLock`, one `DbContext` per operation (see `AGENTS.md`). |
| Time | Local wall-clock times in the configured time zone (`OpeningHours:TimeZone`). |
| Localization | Shared resx files, culture from the account's preferred language, then cookie or browser ([decision 007](decisions.md#007-localization-with-shared-resx-cookie-accept-language)). |
| Logging | Business events in the event log, diagnostics in the technical log ([decision 016](decisions.md#016-event-log-in-the-database-technical-log-as-rolling-file)). |
| Personal data | Deletion participants and anonymization ([decision 034](decisions.md#034-anonymize-instead-of-delete-for-data-kept-for-statistics)). |
| UI design | Theme in `SlotterTheme`, MudBlazor components; specs only state required distinctions ([decision 038](decisions.md#038-specs-state-intent-design-and-technology-live-elsewhere)). |
| Caching | Catalog queries only ([decision 027](decisions.md#027-second-level-cache-for-catalog-queries-only)). |

## 9. Architecture Decisions

See the [decision log](decisions.md).

## 10. Quality Requirements

Functional scenarios are in the specs; tests in `Slotter.Tests` verify them on every pull request, acceptance tests in `Slotter.AcceptanceTests` check scenarios against the running app, UI scenarios in the browser ([decision 039](decisions.md#039-acceptance-tests-with-reqnroll-and-playwright), [decision 043](decisions.md#043-acceptance-tests-for-all-capabilities-fakes-only-at-system-edges)). There are no separate quality scenarios yet. Where the quality goals are checked:

| Goal | Check |
|---|---|
| Correctness | Concurrency tests in `BookingServiceTests` (e.g. `Concurrent_requests_for_the_last_instance`). |
| Maintainability | CI: `dotnet test` (unit, integration and acceptance tests), `openspec validate --all --strict`, strict docs build. |
| Usability | Acceptance tests run main pages in a browser, some in German; other checks are manual. |
| Data protection | `PermissionTests`, `DataCleanupServiceTests`. |
| Operability | Tests run all migrations on PostgreSQL (template database); CI builds the Docker image. |

## 11. Risks and Technical Debt

| Risk | Consequence |
|---|---|
| One process only | Live updates, query cache and reminders are in-process; running several instances needs a shared message bus and cache. |
| One circuit per user | Each open tab holds server memory and a WebSocket connection. |
| Migrations only forward | An update cannot be undone without a database backup. |

## 12. Glossary

| Term | Meaning |
|---|---|
| Resource | Machine, room or seat; a single resource, a set or a member of a set. |
| Set | Bookable resource whose members are its instances; a booking takes one member without naming it. |
| Member | Resource in a set; not bookable itself, can be blocked on its own. |
| Group | Collection of resources for ordering and filtering. |
| Option, value | Choice made when booking (e.g. material), optionally with price. |
| Schedule | Opening hours of a resource, optionally per role. |
| Block | Period in which instances cannot be booked. |
| Event | Scheduled activity that uses or blocks resources, optionally with registration. |
| Spec | Specified behavior in `openspec/specs/`. |
| Change | Proposal with spec deltas in `openspec/changes/`, archived after approval. |
