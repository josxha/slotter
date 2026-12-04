## REMOVED Requirements

### Requirement: Log changes
**Reason**: Role changes are recorded as events (capability `event-log`, requirement "Role events"). Recorded events are mirrored to the technical log.
**Migration**: None. Role changes appear in the event log and in the technical log.

## MODIFIED Requirements

### Requirement: Permission catalog
The system SHALL define a fixed list of permissions, one per management function, each with a localized name and description. Each capability that adds a management function SHALL define its permission in its own spec. Permissions SHALL NOT be created or deleted at runtime.

#### Scenario: Catalog lists permissions
- **WHEN** an authorized user opens the permission selection of a role
- **THEN** every permission defined by the specs is offered, each with a description, and no other
