## ADDED Requirements

### Requirement: Warnings for overridden rules
For holders of "Ignore buffer times" or "Ignore minimum duration", the booking page SHALL also offer start times and durations that only violate these rules, and the details step SHALL show the warnings before saving.

#### Scenario: Duration below the minimum
- **GIVEN** "Embroidery machine" with minimum duration 120 and "assistant" holds "Ignore minimum duration"
- **WHEN** "assistant" selects "Embroidery machine" and 1 hour on `/book`
- **THEN** start times are offered
- **AND** the details step shows the warning "shorter than the minimum duration"
