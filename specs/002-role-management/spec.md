# Feature Specification: Manage Roles

**Feature Branch**: `sdd/speckit-uc02`

**Created**: 2026-12-03

**Status**: Draft

**Input**: User description: "Manage roles (RBAC): authorized users create, edit and delete roles
and assign permissions to them (e.g. manage users, edit email templates, manage resources).
Roles are assigned to users. Permissions are checked in the interface and on the server.
Option: booking for another person is only allowed if that person may book the resource
themselves. Replaces the interim administrator list from the opening hours feature (001)."

## Clarifications

### Session 2026-12-03

- Q: Which permissions does the catalog contain? → A: Only permissions of existing features
  ("Manage roles", "Manage opening hours"); each later feature adds its own permissions.
- Q: Is the option "booking for others requires the person's own permission" implemented now?
  → A: No. Recorded as requirement only; implemented with the booking feature.
- Q: How does the first administrator get "Manage roles"? → A: The first user who signs in
  becomes administrator automatically; the configured administrator list is removed.
- Q: Can the role "Administrator" be edited like other roles? → A: No. Fixed system role: always
  all permissions, cannot be deleted, renamed or have permissions changed; only members change;
  at least 1 member.
- Q: May holders of "Manage roles" change the members of "Administrator"? → A: Yes. "Manage roles"
  grants full administration (PR review, 2026-12-03).

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Define roles with permissions (Priority: P1)

Role managers create a named role and select its permissions from a fixed catalog. They can
rename a role, change its permissions and delete it.

**Why this priority**: Base of all other stories. The legacy system has four fixed roles; their
rights cannot be changed (Ist-Spec UC02-R01).

**Independent Test**: Create role "Shift staff" with "Manage opening hours"; the role is listed
with exactly this permission.

**Acceptance Scenarios**:

1. **Given** no role "Shift staff", **When** a role manager creates "Shift staff" with
   "Manage opening hours", **Then** it is saved and listed with this permission and 0 users.
2. **Given** "Shift staff", **When** the role manager adds "Manage roles" and removes
   "Manage opening hours", **Then** the role holds only "Manage roles".
3. **Given** "Shift staff" exists, **When** a role "shift staff" is created, **Then** saving is
   rejected: name in use (case-insensitive).
4. **Given** a role without permissions, **When** it is saved, **Then** it is saved; it grants
   nothing.
5. **Given** two role managers edit "Shift staff" at the same time, **When** the second saves,
   **Then** the save is rejected with a message; the first change stays.

---

### User Story 2 - Assign roles to users (Priority: P1)

Role managers assign one or more roles to a user and remove them. A user holds the union of the
permissions of all assigned roles. Changes apply without the user signing in again.

**Why this priority**: Without assignment, roles have no effect. Replaces the configured
administrator list of 001.

**Independent Test**: Assign "Shift staff" to user A; A can edit opening hours. Remove it after
confirmation; A's next edit is rejected.

**Acceptance Scenarios**:

1. **Given** user A without roles, **When** the role manager assigns "Shift staff"
   ("Manage opening hours"), **Then** A can create, edit and delete schedules.
2. **Given** A holds "Shift staff" and "Viewer" (no permissions), **When** A's permissions are
   evaluated, **Then** they are the union: "Manage opening hours".
3. **Given** A holds "Shift staff" and has the opening hours editor open, **When** the role
   manager removes the role and confirms, **Then** A's next save is rejected by the server.
4. **Given** the role manager removes a role from a user, **When** they cancel the confirmation,
   **Then** nothing changes.
5. **Given** a user list with 500 users, **When** the role manager searches "mül" or "anna",
   **Then** users matching first name, last name, user name or email (partial,
   case-insensitive) are listed; first and last name together ("anna müller") also match.

---

### User Story 3 - Enforce permissions in interface and server (Priority: P1)

Every protected action checks the permission on the server. The interface shows only menu
entries, pages and buttons the user may use.

**Why this priority**: Legacy system hides the role page but does not check on the server
(Ist-Spec UC02-R03). HiWis asked for a menu with only usable entries (interview Larissa,
2026-11-23).

**Independent Test**: As user without roles, the menu shows no "Roles" entry and no edit actions
for opening hours; calling a management page or action directly is denied.

**Acceptance Scenarios**:

1. **Given** user B without "Manage roles", **When** B opens the menu, **Then** "Roles" is not
   shown; opening the roles page directly shows "access denied".
2. **Given** B without "Manage opening hours", **When** B opens opening hours, **Then** the
   schedules are shown read-only without create, edit or delete actions (001, FR-016).
3. **Given** B without a permission, **When** B triggers the protected action directly
   (bypassing the interface), **Then** the server rejects it and nothing changes.

---

### User Story 4 - Keep administration possible (Priority: P2)

The role "Administrator" is a fixed system role with all permissions and at least one member. The first user who signs in
becomes administrator without configuration or database changes.

**Why this priority**: A lockout would require database access to recover. 001 grants
permissions to configured user names (decision 012).

**Independent Test**: On an empty database, the first user who signs in holds "Administrator";
the second does not. Removing the role from the only administrator is rejected.

**Acceptance Scenarios**:

1. **Given** user C is the only member of "Administrator", **When** anyone removes C from it,
   **Then** the change is rejected with a message naming the reason.
2. **Given** role "Administrator", **When** a role manager tries to delete it, rename it or change
   its permissions, **Then** the change is rejected; the interface offers no such action.
3. **Given** a new installation without users, **When** user E registers and signs in (local)
   or signs in the first time (LDAP), **Then** E holds the role "Administrator" with all
   permissions; user F signing in afterwards holds no role.
4. **Given** "Administrator" has no members (e.g. existing installation before this feature),
   **When** the next user signs in, **Then** that user becomes administrator as in scenario 3.

---

### User Story 5 - Delete roles safely (Priority: P2)

Role managers delete roles they no longer need after confirmation.

**Why this priority**: Rare; must not silently remove access (constitution V).

**Independent Test**: Delete an unassigned role after confirmation; it disappears. Deleting a
role assigned to 3 users asks for confirmation naming 3 users.

**Acceptance Scenarios**:

1. **Given** a role without users, **When** the role manager deletes it and confirms, **Then** it
   is removed.
2. **Given** a role assigned to 3 users, **When** the role manager deletes it, **Then** the
   confirmation names the 3 users; after confirming, the role and its assignments are removed
   and the users lose its permissions.
3. **Given** a delete confirmation, **When** the role manager cancels, **Then** nothing changes.

---

### User Story 6 - Booking for others requires the person's own permission (Priority: P3)

A configurable option: booking for another person is only allowed if that person may book the
resource themselves.

**Why this priority**: Wanted by staff (Use Cases P1 "Rollen verwalten"); in production today via
a local patch (Ist-Spec UC02-R08). Resources and bookings do not exist yet: recorded here,
implemented and tested with the booking feature. Not part of this feature's delivery.

**Independent Test**: With the booking feature.

**Acceptance Scenarios**:

1. **Given** the option is on and user D may not book the laser cutter, **When** a user with
   "Book for others" books the laser cutter for D, **Then** the booking is rejected with a
   message naming D and the resource.
2. **Given** the option is off, **When** the same booking is made, **Then** only the booking
   user's permissions are checked.

---

### Edge Cases

- User with two roles, one is deleted: the user keeps the permissions of the other role.
- Role renamed: assignments stay.
- User deleted: their assignments are removed.
- LDAP user who never signed in: has no account yet and cannot be assigned a role (Ist-Spec
  UC02-R15).
- Role manager removes their own role that grants "Manage roles": allowed unless it leaves
  "Administrator" without members (Story 4); their next role action is rejected.
- Assigning a role the user already holds: no change, no error.
- Permission removed while a page is open: the next action is rejected with a message; the page
  does not fail.
- Last member of "Administrator" deletes their own account: rejected (FR-014).
- Members of a role change while the delete confirmation is open: deletion is rejected; the next
  attempt names the current members.

## Requirements *(mandatory)*

### Functional Requirements

**Roles**

- **FR-001**: Users with "Manage roles" MUST be able to create, view, rename and delete roles,
  except "Administrator" (FR-016).
- **FR-002**: A role MUST have a non-empty name, unique case-insensitively, and MAY have a
  description.
- **FR-003**: Each role MUST hold a set of permissions from the permission catalog (FR-004); the
  set MAY be empty.
- **FR-004**: The permission catalog MUST be fixed by the system and contain "Manage roles" and
  "Manage opening hours". Each later feature adds its own permissions. Each permission MUST have
  a name and a description in English and German.

**Assignment**

- **FR-005**: Users with "Manage roles" MUST be able to assign roles to and remove roles from
  users. A user MAY hold any number of roles, including none.
- **FR-005a**: "Manage roles" grants full administration: holders MAY add users to and remove
  users from "Administrator" and grant "Manage roles" to roles. Only FR-014 limits this.
- **FR-006**: A user's permissions MUST be the union of the permissions of their roles.
- **FR-007**: Changes of roles, permissions and assignments MUST take effect for the affected
  user's next server action, without signing in again.
- **FR-008**: Role managers MUST be able to find users by partial, case-insensitive match on
  first name, last name, user name or email, and by first and last name together.
- **FR-009**: The roles page MUST show for each role its permissions and number of users, and for
  each user their roles.

**Enforcement**

- **FR-010**: Every action that reads or changes protected data MUST check the required
  permission on the server (constitution II).
- **FR-011**: Menu entries, pages and buttons MUST be hidden or disabled when the user lacks the
  permission; direct calls to pages MUST show "access denied".
- **FR-012**: "Manage opening hours" (001, FR-019) MUST be granted through roles instead of the
  configured administrator list.

**Safety**

- **FR-013**: Removing a role from a user and deleting a role MUST require confirmation; the
  delete confirmation MUST name the number of affected users and their names (up to 10, then
  "and N more").
- **FR-014**: The system MUST reject removing the last member of "Administrator".
- **FR-015**: Concurrent edits of one role MUST NOT overwrite each other; the later save is
  rejected.
- **FR-016**: The system MUST provide a fixed role "Administrator" holding all permissions of the
  catalog, including permissions added later. It cannot be deleted or renamed and its
  permissions cannot be changed; only its members can. While "Administrator" has no members, the next user
  who signs in (local or LDAP) MUST be assigned "Administrator" automatically. The configured
  administrator list (001, decision 012) MUST be removed.

**Booking for others**

- **FR-017**: A system setting MUST control whether booking for another person requires that
  person's own permission to book the resource. Default: on (current production behavior).
  Implemented with the booking feature; not part of this delivery.

**General**

- **FR-018**: All texts, role-independent permission names and descriptions MUST be available in
  English and German. Role names are entered by users and not translated.

### Key Entities

- **Permission**: fixed catalog entry; key, name, description. Not created by users.
- **Role**: name (unique), description, set of permissions. Assigned to users. "Administrator" is
  the only system role (FR-016).
- **Role Assignment**: user, role. A user has 0..n roles.
- **User**: existing account (local or LDAP).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A role manager creates a role with 2 permissions and assigns it to a user found by
  last name in under 2 minutes.
- **SC-002**: 100% of protected actions are rejected on the server for users without the
  permission (tested per permission).
- **SC-003**: A permission removed from a user is no longer usable on their next action
  (0 additional sign-ins needed).
- **SC-004**: No sequence of role changes leaves "Administrator" without members.
- **SC-005**: Users without a permission see 0 menu entries or buttons for it.

## Assumptions

- Roles are assigned to users directly, not to groups. Groups for resource booking rights and
  introductions (Ist-Spec UC02-R11, R12) belong to resource management and events.
- Delegated administration per object (legacy admin groups, Ist-Spec UC02-R05, R06) is out of
  scope; permissions apply system-wide.
- Admins do not bypass booking rules automatically (legacy UC02-R09); such exceptions are defined
  with booking.
- No default role for new users; a user without roles can use everything that needs no
  permission (e.g. view opening hours).
- No CSV import/export of roles (legacy UC02-A5).
- Accepted risk of FR-016: on a fresh or upgraded installation the first person to sign in
  becomes administrator; operators sign in first after installing.
- Changes to roles are recorded by the planned event log feature.
- Scale: up to 20 roles, up to 5,000 users.

## Differences from the Legacy System

- Roles with freely assignable permissions instead of four fixed roles.
- Roles assigned to users instead of groups.
- Server-side check for every protected action, including role changes.
- No administrator by configured email address (legacy UC02-R04).
- Confirmation before removing access.
- Lockout protection: "Administrator" keeps at least 1 member.
