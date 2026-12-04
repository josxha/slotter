# Architecture

Architecture documentation of Slotter, structured along the arc42 template (https://arc42.org). Technical decisions are recorded in [decisions](decisions.md).

## 1. Introduction and Goals

### 1.1 Requirements Overview

TODO

### 1.2 Quality Goals

TODO

### 1.3 Stakeholders

TODO

## 2. Constraints

TODO

## 3. Context and Scope

### 3.1 Business Context

TODO

### 3.2 Technical Context

TODO

## 4. Solution Strategy

TODO

## 5. Building Block View

Modules in `Slotter/` (domain rules free of EF Core and UI code, services use `IDbContextFactory`):

| Building block | Folder | Responsibility |
|---|---|---|
| Authentication | `Authentication/` | Local and LDAP sign-in |
| Authorization | `Authorization/` | Permission catalog, permission checks, roles (`RoleService`) |
| Opening hours | `OpeningHours/` | Schedules with parents and exceptions, effective hours (`OpeningHoursCalculator`) |
| Resources | `Bookables/` | Resources, groups, options and values, booking access, role schedules, booking rule check (`BookingRules`, `ResourceService`, `ResourceGroupService`, `ResourceOptionService`) |
| Event log | `EventLog/` | Business events (`IEventRecorder`), query and retention |
| Data | `Data/` | `ApplicationDbContext`, migrations, startup migration |
| UI | `Components/` | Blazor pages; management pages under `Components/Pages/<Module>` |

## 6. Runtime View

TODO

## 7. Deployment View

TODO

## 8. Crosscutting Concepts

TODO

## 9. Architecture Decisions

See [decisions](decisions.md).

## 10. Quality Requirements

TODO

## 11. Risks and Technical Debt

TODO

## 12. Glossary

TODO
