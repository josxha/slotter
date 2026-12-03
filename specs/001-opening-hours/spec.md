# Feature Specification: Manage Opening Hours

**Feature Branch**: `sdd/speckit-uc01`

**Created**: 2026-12-03

**Status**: Draft

**Input**: User description: "Manage opening hours: authorized staff create, edit and delete named
opening-hour schedules (e.g. university building hours, lab opening hours). A schedule has
selectable weekdays, one or more bookable time windows per weekday (e.g. 12:30–13:15 and
13:45–18:30), a validity period (start and end date), date overrides for holidays or deviating
hours, and can be limited by another schedule (lab hours must lie within university hours).
A schedule can only be deleted when it is not in use. The legacy system modelled this with
schedules made of gap-free slot layouts, did not enforce the lab's own opening hours, and had no
date overrides or dependencies between schedules."

## Clarifications

### Session 2026-12-03

- Q: When a window of a schedule lies outside its parent's hours, is saving rejected or allowed?
  → A: Allowed with a warning; effective hours are the intersection with the parent.
- Q: How are different weekly hours over the year (lecture / lecture-free period) modelled?
  → A: Seasonal periods with their own weekly hours inside one schedule; resources are not
  reassigned.
- Q: Who sees opening hours? → A: All signed-in users, read-only.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Define weekly opening hours (Priority: P1)

A staff member with permission to manage opening hours creates a named schedule, selects the
weekdays on which it is open and enters one or more time windows per open weekday. Later they
edit name, weekdays and windows. The schedule then answers, for any date, during which times it
is open.

**Why this priority**: Without a weekly schedule there are no opening hours at all; every other
story refines it. It replaces the legacy slot layout and makes the lab's real opening hours
(Mon–Thu 12:30–18:30, Fri 12:30–15:30) a first-class, enforceable object instead of a visual
highlight.

**Independent Test**: Create the schedule "Lab" with Mon–Thu 12:30–18:30 and Fri 12:30–15:30,
then display the effective opening hours of the following week and check that exactly these
windows appear and Saturday/Sunday are closed.

**Acceptance Scenarios**:

1. **Given** no schedule named "Lab" exists, **When** a staff member creates "Lab" with
   Mon–Thu 12:30–18:30 and Fri 12:30–15:30, **Then** the schedule is saved and listed, and its
   effective opening hours show these windows on the respective weekdays and no window on
   Saturday and Sunday.
2. **Given** a new schedule, **When** the staff member enters two windows 12:30–13:15 and
   13:45–18:30 for Monday, **Then** both windows are saved and Monday is closed between 13:15
   and 13:45.
3. **Given** the schedule "Lab", **When** the staff member changes Friday to 12:30–16:00 and
   saves, **Then** the effective opening hours of every Friday show 12:30–16:00.
4. **Given** a schedule being edited, **When** the staff member enters overlapping windows on
   the same weekday (e.g. 10:00–12:00 and 11:30–14:00) or a window whose end is not after its
   start, **Then** saving is rejected with a message naming the weekday and the conflicting
   windows, and nothing is changed.
5. **Given** a schedule named "Lab" exists, **When** a staff member tries to create another
   schedule named "Lab" (case-insensitive), **Then** saving is rejected with a message that the
   name is already in use.
6. **Given** a weekday is not selected as open, **When** the schedule is saved, **Then** that
   weekday is closed and any windows previously entered for it are discarded.

---

### User Story 2 - Validity and seasonal periods (Priority: P2)

A staff member sets a start date and/or end date for a schedule; outside its validity period the
schedule is closed on every day. Within one schedule they add seasonal periods (e.g.
"Lecture-free period" 2027-08-01 to 2027-09-30) with their own weekly hours, so resources keep
the same schedule all year.

**Why this priority**: Opening hours change with lecture and lecture-free periods; validity
prevents outdated hours from staying active, seasonal periods avoid reassigning resources. Builds
on Story 1.

**Independent Test**: Give "Lab" the validity 2027-03-15 to 2027-12-31 and a seasonal period
2027-08-01 to 2027-09-30 with Mon–Fri 10:00–14:00; check the effective hours on 2027-03-14
(closed), 2027-07-30 (base hours), 2027-08-02 (10:00–14:00) and 2027-10-01 (base hours).

**Acceptance Scenarios**:

1. **Given** "Lab" valid from 2027-03-15 to 2027-07-31, **When** the effective opening hours of
   2027-03-14 and 2027-08-01 are displayed, **Then** both days are closed.
2. **Given** the same schedule, **When** the effective opening hours of Monday 2027-03-15 are
   displayed, **Then** the Monday windows are shown (start and end date are inclusive).
3. **Given** a schedule without start and end date, **When** any date is displayed, **Then** the
   weekly hours apply (unlimited validity).
4. **Given** a schedule being edited, **When** the end date is before the start date, **Then**
   saving is rejected with a message.
5. **Given** "Lab" with base hours Mon–Thu 12:30–18:30 and a seasonal period 2027-08-01 to
   2027-09-30 with Mon–Fri 10:00–14:00, **When** the effective hours of Monday 2027-08-02 and
   Monday 2027-10-04 are displayed, **Then** they are 10:00–14:00 and 12:30–18:30.
6. **Given** a seasonal period 2027-08-01 to 2027-09-30, **When** another seasonal period of the
   same schedule from 2027-09-15 to 2027-10-15 is saved, **Then** saving is rejected with a
   message naming the existing period.
7. **Given** a seasonal period and an override on a date inside it, **When** that date is
   displayed, **Then** the override applies.

---

### User Story 3 - Override single days (Priority: P2)

A staff member adds a date override to a schedule for a single date or a date range: either
"closed" (holiday, closing days) or replacement windows (e.g. 12:30–14:00 on Christmas Eve). An
override replaces the weekly hours of the affected days completely. Overrides can be edited and
removed.

**Why this priority**: Holidays and deviating days occur every semester; the legacy system had no
way to express them over a weekly grid, so staff checked them by hand.

**Independent Test**: Add an override "closed" for 2027-05-06 (a Thursday) and an override
12:30–14:00 for 2027-05-07 to "Lab"; check that the effective hours show these days accordingly
while 2027-05-05 keeps the weekly hours.

**Acceptance Scenarios**:

1. **Given** "Lab" with weekly hours, **When** an override "closed" with reason "Ascension Day"
   is added for 2027-05-06, **Then** the effective opening hours of 2027-05-06 are closed and
   show the reason, and the surrounding days keep their weekly hours.
2. **Given** "Lab", **When** an override with the window 12:30–14:00 is added for 2027-05-07,
   **Then** the effective hours of that day are exactly 12:30–14:00.
3. **Given** "Lab", **When** an override "closed" is added for the range 2027-12-23 to
   2028-01-06, **Then** every day in the range is closed.
4. **Given** an existing override for 2027-05-06, **When** another override is added whose dates
   overlap it, **Then** saving is rejected with a message naming the existing override.
5. **Given** an override, **When** the staff member removes it (after confirming), **Then** the
   weekly hours apply again on its dates.
6. **Given** a weekday that is closed in the weekly hours (e.g. Saturday), **When** an override
   with windows is added for one Saturday, **Then** that Saturday is open during the override's
   windows.

---

### User Story 4 - Limit a schedule by another schedule (Priority: P3)

A staff member selects a parent schedule for a schedule, e.g. "Lab" is limited by "University
building". The schedule can then only be open when its parent is open; closures of the parent
(holidays, validity end, overrides) apply to the child as well.

**Why this priority**: Prevents lab hours from extending beyond building hours and lets a
university-wide holiday be entered once. Valuable but builds on Stories 1–3.

**Independent Test**: Create "University building" (Mon–Fri 07:00–20:00) with an override
"closed" on 2027-05-06, set it as parent of "Lab", and check that "Lab" is closed on 2027-05-06
without an own override.

**Acceptance Scenarios**:

1. **Given** "University building" with an override "closed" on 2027-05-06 and "Lab" limited by
   it, **When** the effective hours of "Lab" on 2027-05-06 are displayed, **Then** "Lab" is
   closed and the parent's closure is named as the reason.
2. **Given** "Lab" limited by "University building" (Mon–Fri 07:00–20:00), **When** a staff member
   saves a "Lab" window that lies partly outside the parent's hours (e.g. Monday 18:00–21:00),
   **Then** the window is saved, a warning names the part outside the parent's hours, and in the
   effective hours of "Lab" this window becomes 18:00–20:00 on Mondays.
3. **Given** schedule A is limited by B, **When** a staff member tries to limit B by A (directly
   or through further schedules), **Then** saving is rejected with a message that the limitation
   would form a cycle.
4. **Given** "Lab" limited by "University building", **When** the effective hours of "Lab" are
   displayed for a week, **Then** every shown window lies within the parent's effective hours.
5. **Given** "Lab" limited by "University building" with "Lab" open Monday 12:30–18:30, **When**
   the parent's Monday hours are later changed to 07:00–17:00, **Then** "Lab" stays unchanged and
   valid, and its effective Monday hours become 12:30–17:00.

---

### User Story 5 - Delete a schedule (Priority: P3)

A staff member deletes a schedule that is no longer needed. A schedule in use cannot be deleted;
the staff member sees what still uses it.

**Why this priority**: Housekeeping; rarely needed, but must not damage dependent data. In the
legacy system deleting a schedule moved or cascaded resources and their reservations.

**Independent Test**: Delete an unused schedule after confirming (it disappears); try to delete
"University building" while "Lab" is limited by it (rejected with "Lab" named).

**Acceptance Scenarios**:

1. **Given** a schedule that no resource and no other schedule refers to, **When** the staff
   member deletes it and confirms, **Then** the schedule and its overrides are removed.
2. **Given** a schedule, **When** the staff member starts deleting and cancels the confirmation,
   **Then** nothing is changed.
3. **Given** "University building" is the parent of "Lab", **When** a staff member tries to delete
   "University building", **Then** deletion is rejected and "Lab" is listed as using it.
4. **Given** a schedule assigned to at least one resource, **When** a staff member tries to delete
   it, **Then** deletion is rejected and the resources are listed.

---

### User Story 6 - View opening hours (Priority: P3)

A signed-in user (e.g. a student or student assistant) looks up when a schedule is open in a
given week, including closed days and their reasons, without access to management functions.

**Why this priority**: Users currently learn about changed hours only through announcements; a
read-only view is useful but not needed to manage hours.

**Independent Test**: Sign in as a user without the management permission, open the opening
hours of "Lab" for a week with an override, and check that hours and reason are shown and no
edit action is available.

**Acceptance Scenarios**:

1. **Given** a signed-in user without the management permission, **When** they open the opening
   hours of "Lab" for a week, **Then** the effective hours of each day are shown, closed days with
   their reason, and no create, edit or delete action is offered or accepted by the server.
2. **Given** a visitor who is not signed in, **When** they open the opening hours, **Then** they
   are asked to sign in.

---

### Edge Cases

- A window ends exactly when the next one starts (12:30–13:15, 13:15–14:00): allowed, the times
  are open without a gap; windows only touching at one point are not overlapping.
- A window ending at midnight is entered as end time 24:00 (end of day); windows crossing midnight
  are not supported.
- All weekdays deselected and no overrides: the schedule is valid but closed on every day; the
  list marks it as "closed on all days".
- Daylight saving time change: windows are wall-clock times in the system time zone and keep
  their clock times on the changeover days.
- An override or seasonal period lies (partly) outside the schedule's validity period: the schedule stays closed on those
  days (validity takes precedence); the staff member is warned on save.
- Two staff members edit the same schedule at the same time: the second save is rejected with a
  message that the schedule was changed in the meantime, so no change is lost silently.
- A user without the permission opens the management page or calls a management action directly:
  access is denied on the server.

## Requirements *(mandatory)*

### Functional Requirements

**Schedules and weekly hours**

- **FR-001**: Authorized staff MUST be able to create, view, edit and delete schedules.
- **FR-002**: A schedule MUST have a name that is unique (case-insensitive) and not empty, and MAY
  have a description.
- **FR-003**: Staff MUST be able to select per weekday whether the schedule is open; for each open
  weekday they MUST be able to enter one or more time windows (start and end time of day).
- **FR-004**: The system MUST reject windows on the same weekday that overlap, and windows whose
  end is not after their start. Windows touching at one point are allowed.
- **FR-005**: Times MUST be entered in steps of 5 minutes; end time 24:00 denotes the end of day.

**Validity**

- **FR-006**: Staff MUST be able to set an optional start date and an optional end date (both
  inclusive); the end date MUST NOT be before the start date.
- **FR-007**: Outside its validity period a schedule MUST be closed on every day.
- **FR-007a**: Staff MUST be able to add seasonal periods to a schedule (e.g. "Lecture-free
  period"), each with a name, a date range (inclusive) and its own weekly hours (same rules as
  FR-003 to FR-005). On dates covered by a seasonal period its weekly hours replace the base weekly
  hours. Seasonal periods of the same schedule MUST NOT overlap in dates. Resources keep
  referencing the same schedule throughout the year.

**Date overrides**

- **FR-008**: Staff MUST be able to add, edit and remove date overrides for a single date or a
  date range, each either "closed" or with one or more replacement windows (same rules as
  FR-004/FR-005), and with an optional reason shown with the effective hours.
- **FR-009**: An override MUST replace the weekly hours completely on its dates; overrides of the
  same schedule MUST NOT overlap in dates.

**Limitation by another schedule**

- **FR-010**: Staff MUST be able to select at most one other schedule as parent ("limited by").
- **FR-011**: The effective opening hours of a schedule with a parent MUST be the intersection of
  its own hours and the parent's effective hours (recursively), so closures of the parent apply
  to the child.
- **FR-012**: Saving a window, seasonal period or override that lies partly or fully outside the
  parent's hours MUST be allowed; the system MUST show a warning naming the affected times, and
  FR-011 cuts the effective hours. Later changes of the parent MUST NOT invalidate the child.
- **FR-013**: The system MUST reject a parent selection that would create a cycle.

**Effective opening hours**

- **FR-014**: The system MUST determine the effective opening hours of a schedule for any date and
  date range, applying in this order: validity (FR-007); override (FR-009), else weekly hours of
  the seasonal period covering the date (FR-007a), else base weekly hours; then limitation by
  parent (FR-011). Other features (resources, bookings) MUST use this result as the
  single source of truth for whether a time is open.
- **FR-015**: Staff MUST be able to display the effective opening hours of a schedule for a chosen
  week, including the reason for closed days caused by an override or by the parent.
- **FR-016**: All signed-in users MUST be able to view the effective opening hours of every
  schedule for a chosen week (read-only, including override reasons).
  Visitors without an account do not see opening hours.

**Deletion**

- **FR-017**: The system MUST reject deleting a schedule that is the parent of another schedule or
  is assigned to a resource, and MUST list the schedules and resources that use it.
- **FR-018**: Deleting a schedule and removing a seasonal period or an override MUST require
  explicit confirmation.

**Access and consistency**

- **FR-019**: Only users with the permission "Manage opening hours" MUST be able to create, edit
  or delete schedules and overrides; this MUST be enforced on the server.
- **FR-020**: Concurrent edits of the same schedule MUST NOT overwrite each other silently; the
  later save is rejected with a message.
- **FR-021**: All times MUST be interpreted in the configured system time zone, independent of
  the user's interface language.
- **FR-022**: All texts and messages of this feature MUST be available in English and German.

### Key Entities

- **Schedule**: Named set of opening hours. Attributes: name (unique), description, optional
  validity start/end, optional parent schedule. Referenced by resources
  (future feature) and by child schedules.
- **Weekly Window**: Time window on one weekday (weekday, start time, end time), belonging to the
  base weekly hours of a schedule or to a seasonal period. A weekday without windows is closed.
- **Seasonal Period**: Named date range of a schedule with its own weekly windows, replacing the
  base weekly hours on its dates.
- **Date Override**: Replacement of the weekly hours of one schedule for a date or date range
  (start date, end date, closed or list of windows, optional reason).
- **Effective Opening Hours** (derived, not stored): open time windows of a schedule on a given
  date, with the reason if closed and the rule that produced them (base hours, seasonal period,
  override, parent).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A staff member can create a schedule with two windows on each of five weekdays in
  under 3 minutes without help.
- **SC-002**: A holiday closure is entered once and takes effect on every schedule limited by the
  schedule it is entered on; no manual checks per schedule are needed.
- **SC-003**: In 100% of attempts, saving overlapping windows, invalid validity ranges, overlapping
  overrides or cyclic limitations is rejected with a message that names the problem.
- **SC-004**: For any date, the effective opening hours shown in the weekly view match the defined
  weekly hours, validity, overrides and parent limitation (verified by acceptance tests of
  Stories 1–4).
- **SC-005**: No schedule that is still used by a resource or another schedule can be deleted.

## Assumptions

- Permissions: The feature defines the permission "Manage opening hours". Until role management
  exists, administrators hold it. Per-schedule administrator groups of the legacy system are not
  carried over.
- Slot length (e.g. 15 or 30 minutes), minimum booking duration and whether a booking may end
  outside opening hours are properties of resources and bookings, not of schedules; schedules
  only define when something is open.
- Resources do not exist yet; the deletion check against resources (FR-017, Story 5 scenario 4)
  becomes testable once resources reference schedules.
- Changing opening hours does not change or cancel existing bookings; how bookings outside new
  hours are handled is defined with the booking feature.
- There is no "default schedule": every resource will reference its schedule explicitly.
- Time windows within one day; overnight opening is out of scope.
- Scale: a few dozen schedules with a few seasonal periods and overrides each per year.
- Communicating changed opening hours to users (announcements, emails) is out of scope.
- Who changed a schedule and when is recorded through the planned event log feature; this
  feature only needs to report its changes to it once it exists.

## Differences from the Legacy System

- Opening hours are defined as open windows per weekday instead of a gap-free 00:00–24:00 slot
  layout with bookable and blocked slots.
- The lab's own opening hours become an enforceable schedule instead of a visual highlight.
- New: date overrides and seasonal periods over a weekly schedule, limitation by a parent
  schedule.
- Deleting a schedule in use is rejected instead of moving or cascading resources and their
  reservations.
- Week start, visible days, peak times, calendar subscription and the default schedule are not
  part of schedules.
- Time zone no longer depends on the interface language.
