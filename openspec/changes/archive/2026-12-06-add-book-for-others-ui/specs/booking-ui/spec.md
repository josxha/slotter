## ADDED Requirements

### Requirement: Book for another user
For holders of "book for others" and administrators, the booking page SHALL show a required field "Book for" that searches active users, and a button "For me" that fills in the signed-in user. The resources and later steps SHALL be shown only after a user is chosen. Choosing a user SHALL restart the booking at the resources and offer what may be booked for that user. The booking SHALL be saved for that user.

#### Scenario: Staff book for a member
- **GIVEN** "assistant" holds "book resources" and "book for others", and "Laser cutter" is bookable only by role "Laser", which "jdoe" holds and "assistant" does not
- **WHEN** "assistant" chooses "jdoe" in "Book for"
- **THEN** "Laser cutter" is offered with the start times of the opening hours that apply to "jdoe", and the saved booking is for "jdoe"

#### Scenario: Book without access
- **GIVEN** "assistant" holds "book for others" and "book without access"
- **WHEN** "assistant" chooses "jdoe" in "Book for"
- **THEN** all resources are offered, including those "jdoe" has no access to

#### Scenario: Deactivated users are not offered
- **GIVEN** the account of "bsmith" is deactivated
- **WHEN** "assistant" searches "bsmith" in "Book for"
- **THEN** "bsmith" is not offered, and a new booking for "bsmith" is rejected

#### Scenario: Calendar after saving without view bookings
- **GIVEN** "assistant" holds "book for others" but not "view bookings"
- **WHEN** "assistant" saves a booking for "jdoe"
- **THEN** the calendar opens instead of the booking

#### Scenario: User required first
- **GIVEN** "assistant" holds "book resources" and "book for others"
- **WHEN** "assistant" opens `/book`
- **THEN** only "Book for" and "For me" are shown, and the resources appear after "assistant" chooses a user or selects "For me"

#### Scenario: From the calendar
- **GIVEN** "assistant" holds "book for others" and opens `/book?resource=3&start=2027-01-04T10:00&end=2027-01-04T11:00` from the calendar
- **WHEN** "assistant" chooses "jdoe" in "Book for"
- **THEN** before the choice only "Book for", "For me" and a hint to choose the user are shown, and after it resource 3 and the time are preselected if "jdoe" may book them

#### Scenario: Without book for others
- **GIVEN** "jdoe" holds "book resources" but not "book for others"
- **WHEN** "jdoe" opens `/book`
- **THEN** no "Book for" field is shown

## MODIFIED Requirements

### Requirement: Resource selection
The booking page SHALL show the resources the user the booking is for may book as selectable chips (several selectable), with group filter chips above; selected groups limit the shown resources, selected resources stay shown. `/book?resource={id}` SHALL preselect that resource. When staff change a booking, the edit form SHALL list the resources and option values the booking's user may use, or all with "book without access"; resources already on the booking SHALL stay selectable.

#### Scenario: Only bookable resources
- **GIVEN** "jdoe" holds "book resources" and has access to "Prusa MK4" but not to "Laser cutter"
- **WHEN** "jdoe" opens `/book`
- **THEN** "Prusa MK4" is shown as chip and "Laser cutter" is not

#### Scenario: Group filter
- **GIVEN** "Prusa MK4" in group "3D printing" and "Laser cutter" in group "Laser"
- **WHEN** the user selects the group chip "Laser"
- **THEN** only "Laser cutter" is shown

#### Scenario: Values of the booking's user
- **GIVEN** value "Resin" is restricted to a role of "jdoe" that "assistant" does not have
- **WHEN** "assistant" edits a booking of "jdoe" for "Prusa MK4"
- **THEN** "Resin" is offered for "Material"

#### Scenario: Preselected resource
- **WHEN** the user opens `/book?resource=3`
- **THEN** the resource with id 3 is selected

### Requirement: Any of a group
For each selected group with at least two resources the user the booking is for may book, the booking page SHALL offer a chip "any" directly before the group's resources. Selecting it SHALL deselect single resources of that group, and selecting a single resource of the group SHALL deselect it. It can be combined with resources of other groups.

#### Scenario: Any chip for a selected group
- **GIVEN** "Prusa MK4", "Prusa XL" and "Bambu X1" in group "3D printing"; "jdoe" has access to "Prusa MK4" and "Prusa XL" only
- **WHEN** "jdoe" selects the group chip "3D printing"
- **THEN** the chip "any" is shown directly before "Prusa MK4" and "Prusa XL"

#### Scenario: Any deselects single resources of the group
- **GIVEN** "Prusa MK4" is selected
- **WHEN** the user selects "any" of "3D printing"
- **THEN** "Prusa MK4" is no longer selected

#### Scenario: Single resource deselects any
- **GIVEN** "any" of "3D printing" is selected
- **WHEN** the user selects "Prusa MK4"
- **THEN** "any" of "3D printing" is no longer selected

#### Scenario: No any with one resource
- **GIVEN** "jdoe" may book only one resource of group "Laser"
- **WHEN** "jdoe" selects the group chip "Laser"
- **THEN** no chip "any" is shown for "Laser"
