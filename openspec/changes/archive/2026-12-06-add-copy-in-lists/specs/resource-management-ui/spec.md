## ADDED Requirements

### Requirement: Copy a resource
The resource list SHALL offer "copy" for every resource. It SHALL open the new resource form filled with all settings of that resource, including group, options, access roles and role schedules, and the name followed by "(copy)". Nothing SHALL be saved until the user saves the form.

#### Scenario: Second machine of the same kind
- **GIVEN** a resource "Laser cutter" with the option "Material" and the access role "Laser"
- **WHEN** the user chooses "copy", renames it to "Laser cutter 2" and saves
- **THEN** "Laser cutter 2" exists with the option "Material" and the access role "Laser", and "Laser cutter" is unchanged
