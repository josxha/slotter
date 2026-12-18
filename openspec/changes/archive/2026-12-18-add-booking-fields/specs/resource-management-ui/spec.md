## ADDED Requirements

### Requirement: Booking fields in resource and group forms
The resource form and the group form SHALL offer a list of booking fields with label, type, choices, checklist items or maximum length, required, link, phase ("when booking", "feedback") and, for feedback fields, who gives them ("user", "staff", "both", "either"). Fields SHALL be added, removed and reordered like event registration questions.

#### Scenario: Add a field to a resource
- **WHEN** the user adds the required text field "Cost centre" asked when booking to "Laser cutter" and saves
- **THEN** booking "Laser cutter" asks for "Cost centre"
