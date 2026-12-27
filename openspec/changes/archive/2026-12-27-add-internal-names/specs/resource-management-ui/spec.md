## MODIFIED Requirements

### Requirement: Booking fields in resource and group forms
The resource form and the group form SHALL offer a list of assigned booking fields, each chosen from the field list by its name with a flag "required" (not offered for checklists), showing its label, type and phase. Fields SHALL be added, removed and reordered like event registration questions.

#### Scenario: Add a field to a resource
- **GIVEN** the text field "Cost centre" asked when booking exists
- **WHEN** the user assigns the field "Cost centre" as required to "Laser cutter" and saves
- **THEN** booking "Laser cutter" asks for "Cost centre"

#### Scenario: Choose between fields with the same label
- **GIVEN** the fields "Purpose (3D printing)" and "Purpose (wood shop)" both with the label "Purpose"
- **WHEN** the user opens the field choice in the form of "Laser cutter"
- **THEN** both fields are offered by their names
