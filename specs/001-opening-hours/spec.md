# Feature Specification: Manage Opening Hours

**Feature Branch**: `sdd/speckit-uc01`

**Created**: 2026-12-03

**Status**: Draft

**Input**: User description: "Manage opening hours: authorized staff create, edit and delete named
schedules (e.g. university building, lab). A schedule has selectable weekdays, one or more time
windows per weekday (e.g. 12:30–13:15 and 13:45–18:30), a validity period, date overrides for
holidays or deviating hours, and can be limited by another schedule. A schedule in use cannot be
deleted."

## Clarifications

### Session 2026-12-03

- Q: A window lies outside the parent's hours: reject or allow? → A: Allow with a warning;
  effective hours are the intersection with the parent.
- Q: How are different weekly hours over the year modelled? → A: Seasonal periods with own weekly
  hours inside one schedule; resources are not reassigned.
- Q: Who sees opening hours? → A: All signed-in users, read-only.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Define weekly opening hours (Priority: P1)

Staff create a named schedule, select open weekdays and enter one or more time windows per open
weekday. They can edit name, weekdays and windows.

**Why this priority**: Base for all other stories. Makes the lab hours (Mon–Thu 12:30–18:30,
Fri 12:30–15:30) enforceable; in the legacy system they were only highlighted.

**Independent Test**: Create "Lab" with Mon–Thu 12:30–18:30 and Fri 12:30–15:30; the effective
hours of the next week show exactly these windows, Sat/Sun closed.

**Acceptance Scenarios**:

1. **Given** no schedule "Lab", **When** staff create "Lab" with Mon–Thu 12:30–18:30 and
   Fri 12:30–15:30, **Then** it is saved, listed, and its effective hours show these windows and
   Sat/Sun closed.
2. **Given** a new schedule, **When** staff enter 12:30–13:15 and 13:45–18:30 for Monday,
   **Then** both are saved and Monday is closed 13:15–13:45.
3. **Given** "Lab", **When** staff change Friday to 12:30–16:00, **Then** every Friday shows
   12:30–16:00.
4. **Given** a schedule being edited, **When** windows on one weekday overlap (10:00–12:00 and
   11:30–14:00) or a window ends before or at its start, **Then** saving is rejected with a
   message naming weekday and windows; nothing changes.
5. **Given** "Lab" exists, **When** staff create another schedule "lab", **Then** saving is
   rejected: name in use (case-insensitive).
6. **Given** a weekday not selected as open, **When** the schedule is saved, **Then** the weekday
   is closed and its windows are discarded.

---

### User Story 2 - Validity and seasonal periods (Priority: P2)

Staff set an optional start and end date; outside this period the schedule is closed. Staff add
seasonal periods (e.g. "Lecture-free period" 2027-08-01 to 2027-09-30) with own weekly hours.

**Why this priority**: Hours change between lecture and lecture-free periods. Resources keep one
schedule all year.

**Independent Test**: "Lab" valid 2027-03-15 to 2027-12-31 with seasonal period 2027-08-01 to
2027-09-30 (Mon–Fri 10:00–14:00): 2027-03-14 closed, 2027-07-30 base hours, 2027-08-02
10:00–14:00, 2027-10-01 base hours.

**Acceptance Scenarios**:

1. **Given** "Lab" valid 2027-03-15 to 2027-07-31, **When** 2027-03-14 and 2027-08-01 are
   displayed, **Then** both are closed.
2. **Given** the same schedule, **When** Monday 2027-03-15 is displayed, **Then** the Monday
   windows are shown (start and end date inclusive).
3. **Given** a schedule without start and end date, **When** any date is displayed, **Then** the
   weekly hours apply.
4. **Given** a schedule being edited, **When** the end date is before the start date, **Then**
   saving is rejected.
5. **Given** "Lab" with base hours Mon–Thu 12:30–18:30 and seasonal period 2027-08-01 to
   2027-09-30 with Mon–Fri 10:00–14:00, **When** Mondays 2027-08-02 and 2027-10-04 are
   displayed, **Then** they show 10:00–14:00 and 12:30–18:30.
6. **Given** seasonal period 2027-08-01 to 2027-09-30, **When** a second period 2027-09-15 to
   2027-10-15 is saved for the same schedule, **Then** saving is rejected, naming the existing
   period.
7. **Given** a seasonal period and an override on a date inside it, **When** that date is
   displayed, **Then** the override applies.

---

### User Story 3 - Override single days (Priority: P2)

Staff add an override for a date or date range: "closed" or replacement windows. It replaces the
weekly hours of these days. Overrides can be edited and removed.

**Why this priority**: Holidays and deviating days occur every semester. The legacy system could
not express them over a weekly grid; staff checked them manually.

**Independent Test**: In "Lab", override 2027-05-06 "closed" and 2027-05-07 12:30–14:00;
2027-05-05 keeps the weekly hours.

**Acceptance Scenarios**:

1. **Given** "Lab", **When** an override "closed" with reason "Ascension Day" is added for
   2027-05-06, **Then** 2027-05-06 is closed with this reason; adjacent days are unchanged.
2. **Given** "Lab", **When** an override 12:30–14:00 is added for 2027-05-07, **Then** that day
   is open exactly 12:30–14:00.
3. **Given** "Lab", **When** an override "closed" is added for 2027-12-23 to 2028-01-06, **Then**
   every day in the range is closed.
4. **Given** an override for 2027-05-06, **When** another override overlapping this date is
   added, **Then** saving is rejected, naming the existing override.
5. **Given** an override, **When** staff remove it and confirm, **Then** the weekly hours apply
   again.
6. **Given** Saturday is closed in the weekly hours, **When** an override with windows is added
   for one Saturday, **Then** that Saturday is open during these windows.

---

### User Story 4 - Limit a schedule by another schedule (Priority: P3)

Staff select a parent schedule, e.g. "Lab" limited by "University building". The child is open
only when the parent is open; parent closures apply to the child.

**Why this priority**: Lab hours stay within building hours; a university holiday is entered
once. Depends on Stories 1–3.

**Independent Test**: "University building" (Mon–Fri 07:00–20:00) with override "closed" on
2027-05-06 is parent of "Lab"; "Lab" is closed on 2027-05-06 without own override.

**Acceptance Scenarios**:

1. **Given** "University building" closed on 2027-05-06 by override and "Lab" limited by it,
   **When** "Lab" on 2027-05-06 is displayed, **Then** it is closed with the parent's closure as
   reason.
2. **Given** "Lab" limited by "University building" (Mon–Fri 07:00–20:00), **When** staff save a
   "Lab" window Monday 18:00–21:00, **Then** it is saved with a warning naming 20:00–21:00, and
   the effective window is 18:00–20:00.
3. **Given** A is limited by B, **When** staff limit B by A (directly or via other schedules),
   **Then** saving is rejected: cycle.
4. **Given** "Lab" limited by "University building", **When** a week of "Lab" is displayed,
   **Then** every window lies within the parent's effective hours.
5. **Given** "Lab" open Monday 12:30–18:30 and limited by "University building", **When** the
   parent's Monday hours change to 07:00–17:00, **Then** "Lab" is unchanged and its effective
   Monday hours are 12:30–17:00.

---

### User Story 5 - Delete a schedule (Priority: P3)

Staff delete a schedule that is not in use. If it is in use, deletion is rejected and its users
are listed.

**Why this priority**: Rare, but must not damage dependent data. The legacy system moved or
cascaded resources and reservations on deletion.

**Independent Test**: Delete an unused schedule after confirmation; deleting "University
building" while it is parent of "Lab" is rejected, naming "Lab".

**Acceptance Scenarios**:

1. **Given** a schedule without referencing resources or schedules, **When** staff delete it and
   confirm, **Then** it is removed with its seasonal periods and overrides.
2. **Given** a schedule, **When** staff cancel the delete confirmation, **Then** nothing changes.
3. **Given** "University building" is parent of "Lab", **When** staff delete "University
   building", **Then** deletion is rejected, listing "Lab".
4. **Given** a schedule assigned to a resource, **When** staff delete it, **Then** deletion is
   rejected, listing the resources.

---

### User Story 6 - View opening hours (Priority: P3)

Signed-in users view the effective hours of a schedule for a week, including closed days and
reasons, without management functions.

**Why this priority**: Users learn about changed hours only through announcements today. Not
needed to manage hours.

**Independent Test**: As a user without the management permission, open "Lab" for a week with an
override; hours and reason are shown, no edit action is available.

**Acceptance Scenarios**:

1. **Given** a signed-in user without the management permission, **When** they open "Lab" for a
   week, **Then** each day's effective hours and closure reasons are shown; create, edit and
   delete are neither offered nor accepted by the server.
2. **Given** a visitor who is not signed in, **When** they open the opening hours, **Then** they
   are asked to sign in.

---

### Edge Cases

- Touching windows (12:30–13:15, 13:15–14:00) do not overlap and are allowed.
- End of day is entered as 24:00; windows across midnight are not supported.
- No weekday selected and no overrides: valid, closed every day, listed as "closed on all days".
- Daylight saving change: windows keep their wall-clock times in the system time zone.
- Override or seasonal period (partly) outside the validity period: those days stay closed;
  warning on save.
- Concurrent edits of one schedule: the second save is rejected with a message.
- User without permission calls a management action directly: denied by the server.

## Requirements *(mandatory)*

### Functional Requirements

**Schedules and weekly hours**

- **FR-001**: Authorized staff MUST be able to create, view, edit and delete schedules.
- **FR-002**: A schedule MUST have a non-empty name, unique case-insensitively, and MAY have a
  description.
- **FR-003**: Staff MUST be able to mark each weekday as open and enter one or more time windows
  (start, end) per open weekday.
- **FR-004**: The system MUST reject overlapping windows on the same weekday and windows whose end
  is not after their start. Touching windows are allowed.
- **FR-005**: Times MUST use 5-minute steps; 24:00 is end of day.

**Validity and seasonal periods**

- **FR-006**: Staff MUST be able to set an optional start and end date (inclusive); end MUST NOT
  be before start.
- **FR-007**: Outside its validity period a schedule MUST be closed.
- **FR-007a**: Staff MUST be able to add seasonal periods to a schedule: name, date range
  (inclusive), own weekly hours (FR-003 to FR-005). On covered dates they replace the base weekly
  hours. Periods of one schedule MUST NOT overlap.

**Date overrides**

- **FR-008**: Staff MUST be able to add, edit and remove overrides for a date or date range:
  "closed" or replacement windows (FR-004, FR-005), with an optional reason.
- **FR-009**: An override MUST replace the weekly hours completely on its dates. Overrides of one
  schedule MUST NOT overlap.

**Limitation by another schedule**

- **FR-010**: Staff MUST be able to select at most one other schedule as parent.
- **FR-011**: Effective hours of a schedule with a parent MUST be the intersection of its own
  hours and the parent's effective hours (recursive).
- **FR-012**: Windows, seasonal periods and overrides outside the parent's hours MUST be saved
  with a warning naming the affected times. Parent changes MUST NOT invalidate the child.
- **FR-013**: The system MUST reject a parent selection that creates a cycle.

**Effective opening hours**

- **FR-014**: The system MUST determine the effective hours of a schedule for any date in this
  order: validity (FR-007); override (FR-009), else seasonal period (FR-007a), else base weekly
  hours; then parent (FR-011). Resources and bookings MUST use this result to decide whether a
  time is open.
- **FR-015**: Staff MUST be able to display the effective hours of a schedule for a chosen week,
  with the reason for days closed by an override or the parent.
- **FR-016**: All signed-in users MUST be able to view effective hours and override reasons of
  every schedule for a chosen week, read-only. Visitors without an account MUST NOT.

**Deletion**

- **FR-017**: The system MUST reject deleting a schedule that is a parent or assigned to a
  resource, and list these schedules and resources.
- **FR-018**: Deleting a schedule, seasonal period or override MUST require confirmation.

**Access and consistency**

- **FR-019**: Only users with the permission "Manage opening hours" MUST be able to change
  schedules, seasonal periods and overrides, enforced on the server.
- **FR-020**: Concurrent edits of one schedule MUST NOT overwrite each other; the later save is
  rejected.
- **FR-021**: Times MUST be interpreted in the configured system time zone, independent of the
  interface language.
- **FR-022**: All texts MUST be available in English and German.

### Key Entities

- **Schedule**: name (unique), description, optional validity start/end, optional parent.
  Referenced by resources (future feature) and child schedules.
- **Weekly Window**: weekday, start, end. Belongs to the base weekly hours or a seasonal period.
  A weekday without windows is closed.
- **Seasonal Period**: name, date range, weekly windows; replaces the base weekly hours on its
  dates.
- **Date Override**: date range, closed or windows, optional reason.
- **Effective Opening Hours** (derived): open windows of a schedule on a date, closure reason, and
  source (base hours, seasonal period, override, parent).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Staff create a schedule with two windows on each of five weekdays in under
  3 minutes.
- **SC-002**: A holiday entered once on a parent applies to all limited schedules without further
  entries.
- **SC-003**: 100% of invalid inputs (overlapping windows, periods or overrides, invalid date
  ranges, cycles) are rejected with a message naming the problem.
- **SC-004**: Effective hours match weekly hours, seasonal periods, validity, overrides and parent
  for every tested date (acceptance tests of Stories 1–4).
- **SC-005**: No schedule used by a resource or another schedule can be deleted.

## Assumptions

- Permission "Manage opening hours" is held by administrators until role management exists.
  Per-schedule admin groups of the legacy system are not carried over.
- Slot length, minimum booking duration and booking end outside opening hours are resource or
  booking properties, not schedule properties.
- Resources do not exist yet; FR-017 for resources (Story 5, scenario 4) is testable once they do.
- Changing hours does not change existing bookings; handling is defined in the booking feature.
- No default schedule; each resource references its schedule explicitly.
- No overnight windows.
- Scale: a few dozen schedules, each with a few seasonal periods and overrides per year.
- Announcing changed hours to users is out of scope.
- Change history is recorded by the planned event log feature.

## Differences from the Legacy System

- Open windows per weekday instead of a gap-free 00:00–24:00 layout of bookable and blocked slots.
- Lab hours are an enforced schedule instead of a template highlight.
- New: date overrides, seasonal periods, parent limitation.
- Deleting a schedule in use is rejected instead of moving or cascading resources and
  reservations.
- Removed: week start, visible days, peak times, calendar subscription, default schedule.
- Time zone is independent of the interface language.
