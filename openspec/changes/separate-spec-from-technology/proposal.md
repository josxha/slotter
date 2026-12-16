## Why

The specs are the source of Slotter and should stay valid if Slotter is implemented with other architecture decisions (e.g. PHP instead of .NET). Several requirements describe the current design (colours, component types, placement, pixel widths) or technology (transaction, cookie, database) instead of what users and operators need. A design change such as a button colour then becomes a spec change, and a reimplementation is bound to one look.

## What Changes

- Specs state intent: what users can do and perceive, required distinctions and quality constraints. Concrete design lives in the theme and components of the code.
- `app-layout`: "Neutral colours" is removed; user menu, language selection and tab title no longer name app bar, dropdown, drawer or placement.
- `booking-calendar`, `booking-ui`, `event-management-ui`, `event-registration-ui`, `opening-hours-management-ui`, `resource-management-ui`, `user-management-ui`, `blocked-time-management-ui`: chips, tabs, switches, swatches, column headers, colours of entries and diffs, 960 px and "below the grid" become neutral wording (selection, views, marked, distinguishable not by colour alone, wide and narrow screens).
- `data-cleanup`: "one transaction" becomes "atomic". `user-management`: "persistent cookie" becomes "remember me". `event-log`: the purpose no longer names the database.
- `email-delivery`: "Development mail server" is removed; the test stack with a mail catcher is deployment tooling, documented in the get-started docs.
- Kept in the specs: texts, URLs, configuration keys and the schedule colour, because it is data the user enters.
- Rule in `openspec/config.yaml` and the change workflow describe the split.

Behavior does not change. Scenario titles stay where OpenSpec cannot rename them.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `app-layout`, `booking-calendar`, `booking-ui`, `event-management-ui`, `event-registration-ui`, `opening-hours-management-ui`, `resource-management-ui`, `user-management-ui`, `blocked-time-management-ui`: design-neutral wording.
- `data-cleanup`, `user-management`: wording without technology.
- `email-delivery`: requirement removed.

## Impact

- Specs, `openspec/config.yaml`, `docs/development/index.md`, `AGENTS.md`, `CONTRIBUTING.md`. No code change.
