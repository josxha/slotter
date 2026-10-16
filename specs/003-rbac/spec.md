# Feature Specification: Role-based permissions (RBAC), milestone 1

**Feature Branch**: `claude/project-thread-c0fu2a`

**Created**: 2026-10-16

**Status**: Implemented

**Input**: User description: "Gruppen verwalten: Gruppen können Berechtigungen zugewiesen werden (RBAC). Beispiele: Nutzer verwalten, E-Mail Templates bearbeiten, Ressourcen verwalten, ... Database-driven RBAC on top of ASP.NET Core Identity roles: a permission catalog defined by the application (`Users.Edit`, ...), `Permissions` and `RolePermissions` tables, `Permission:<name>` policies with a custom requirement, handler and dynamic policy provider, an `IPermissionService` that reads the database per check with short-lived contexts, and an admin UI to create roles and assign permissions, protected by its own permission and with explicit delegation rules. Next milestone: permission entities and migration, permission service and dynamic policy provider, then the role-permission management screen." Clarified with the owner: keep SQLite for now; on first start the database gets default roles, currently only `Admin` with all permissions.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Administrator role exists from the start (Priority: P1)

When the application starts against a migrated database, the permission catalog and an `Admin`
role holding every permission exist. The users named in the configuration get the `Admin` role,
so there is always someone who can manage roles.

**Why this priority**: Without a first administrator nobody can assign anything; every other story
depends on it.

**Independent Test**: Start the app with `Rbac:AdminUsers` naming a registered user, sign in as that
user and open the role management page.

**Acceptance Scenarios**:

1. **Given** a migrated database without roles, **When** the app starts, **Then** the `Admin` role
   exists and holds every permission of the catalog.
2. **Given** a permission added to the catalog in code, **When** the app starts, **Then** the
   permission exists in the database and `Admin` holds it.
3. **Given** `Rbac:AdminUsers` contains the user name or email of an existing user, **When** the app
   starts, **Then** that user is a member of `Admin`.
4. **Given** the app is started again, **When** nothing changed, **Then** no duplicate roles,
   permissions or assignments are created.

---

### User Story 2 - Manage roles and their permissions (Priority: P1)

A user with the "Manage roles" permission opens the role management page, creates a role such as
"Ressourcenverwaltung", ticks the permissions it should grant and saves. They can rename and delete
roles they created.

**Why this priority**: This is the screen the feature is about; it turns the catalog into usable
groups.

**Independent Test**: As an administrator create a role, assign two permissions, reload the page and
see the same assignment; rename and delete the role.

**Acceptance Scenarios**:

1. **Given** a user with "Manage roles", **When** they open the navigation, **Then** they see a
   "Roles" entry leading to `/admin/roles`.
2. **Given** the role page, **When** they create a role with a new name, **Then** it appears in the
   list without permissions.
3. **Given** a role is selected, **When** they tick permissions and save, **Then** the assignment is
   stored and shown after a reload.
4. **Given** a role name that already exists (ignoring case), **When** they create or rename a role
   to it, **Then** an error is shown and nothing changes.
5. **Given** a role other than `Admin`, **When** they delete it and confirm, **Then** the role and its
   permission assignments are removed and its members lose it.
6. **Given** the `Admin` role, **When** it is selected, **Then** its name and permissions are shown
   read-only and it cannot be deleted.

---

### User Story 3 - Access is enforced by permissions (Priority: P1)

Pages and server-side operations check the signed-in user's permissions in the database, so a user
without a permission can neither see nor use what it protects, and changed assignments apply on the
next check without signing in again.

**Why this priority**: Hiding UI alone is not security; the enforcement is the core of RBAC.

**Independent Test**: As a user without "Manage roles" open `/admin/roles` directly; then grant the
permission through a role and open it again without signing out.

**Acceptance Scenarios**:

1. **Given** a signed-in user without "Manage roles", **When** they open `/admin/roles`, **Then**
   they see the access-denied message and no "Roles" navigation entry.
2. **Given** an anonymous visitor, **When** they open `/admin/roles`, **Then** they are redirected to
   the login page.
3. **Given** a user whose role just received "Manage roles", **When** they navigate to
   `/admin/roles`, **Then** the page opens without signing in again.
4. **Given** a user who lost "Manage roles" while the page is open, **When** they try to save,
   **Then** the operation is refused with an error.

---

### User Story 4 - No self-escalation (Priority: P2)

A role manager can only grant or revoke permissions they hold themselves, so managing roles does not
let anyone give themselves more rights than they already have.

**Why this priority**: Explicit delegation rules are a stated security requirement, but they matter
only once there are role managers besides `Admin`.

**Independent Test**: Give a user a role with only "Manage roles"; as that user the other
permissions are shown disabled and a forged save containing them is refused.

**Acceptance Scenarios**:

1. **Given** a role manager without "Manage users", **When** they edit a role, **Then** the "Manage
   users" checkbox is disabled.
2. **Given** a request that adds or removes a permission the caller does not hold, **When** it
   reaches the server, **Then** it is refused and nothing is stored.

### Edge Cases

- The database has pending migrations at startup: seeding is skipped with a warning instead of
  crashing; it runs on the next start after the migrations are applied.
- A name in `Rbac:AdminUsers` does not match any user yet: it is logged and retried on the next start.
- A permission removed from the catalog in code is removed from the database together with its
  assignments on the next start.
- A role manager removes "Manage roles" from their own role: allowed; they lose access on the next
  check. `Admin` cannot be changed, so access cannot be lost entirely.
- Role names are trimmed; empty names and names longer than 256 characters are rejected.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The application MUST define its permission catalog in code. Initial catalog:
  `Roles.Manage`, `Users.Manage`, `EmailTemplates.Edit`, `Resources.Manage`.
- **FR-002**: Permissions and role-permission assignments MUST be stored in the database; an
  assignment is unique per role and permission.
- **FR-003**: On startup the application MUST synchronize the catalog to the database, ensure the
  `Admin` role exists with every permission, and add the users named in `Rbac:AdminUsers` (user name
  or email) to `Admin`. The startup step MUST be idempotent and MUST NOT remove users from roles.
- **FR-004**: Pages and operations MUST be protectable by a policy named `Permission:<name>`; the
  check MUST read the user's roles and permissions from the database on every evaluation.
- **FR-005**: The role management page `/admin/roles` MUST require `Roles.Manage`; its navigation
  entry MUST be shown only to users holding it.
- **FR-006**: Users with `Roles.Manage` MUST be able to create, rename and delete roles and set the
  permissions of a role.
- **FR-007**: Every role management operation MUST check `Roles.Manage` on the server, independent
  of the UI.
- **FR-008**: A caller MUST only be able to add or remove permissions they hold themselves.
- **FR-009**: The `Admin` role MUST NOT be renamed, deleted or have its permissions changed.
- **FR-010**: Every role and permission change MUST be written to the application log with the
  acting user, the role and the change.
- **FR-011**: All new UI text, including permission names and descriptions, MUST be available in
  English and German.

### Key Entities

- **Permission**: An application capability with a unique technical name (`Users.Manage`); display
  name and description come from the localized resources.
- **Role**: The existing Identity role; groups permissions and is assigned to users.
- **Role permission**: The assignment of one permission to one role.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: After the first start, 100% of catalog permissions are assigned to `Admin`, and a
  second start creates 0 additional rows.
- **SC-002**: An administrator can create a role and assign permissions in under one minute.
- **SC-003**: 0 role management operations succeed for users without `Roles.Manage`, including
  direct requests that bypass the UI.
- **SC-004**: A permission change applies to the affected user's next page navigation without
  signing in again.

## Assumptions

- "Gruppen" are Identity roles; no separate group concept is introduced.
- Assigning roles to users in the UI, a persistent audit table and caching are follow-up milestones;
  until then `Admin` membership comes from configuration and audit entries go to the log.
- `Users.Manage`, `EmailTemplates.Edit` and `Resources.Manage` exist in the catalog for the upcoming
  features but protect nothing yet.
- SQLite stays the database (owner decision); PostgreSQL is a separate change.
- The `Admin` role name is not localized; it is data, like any other role name.
