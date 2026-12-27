## ADDED Requirements

### Requirement: Required quiz on the event page
If an event requires a quiz, the event page SHALL name the quiz with a link to its quiz page and show whether the current user holds a valid pass and until when. Without a valid pass it SHALL show "Take quiz" instead of "Register" or "Join waiting list". The quiz page opened from there SHALL offer the way back to the event.

#### Scenario: Quiz before registering
- **GIVEN** "Laser cutter introduction" requires the quiz "Laser safety" and "jdoe" holds no valid pass of it
- **WHEN** "jdoe" opens the event page of "Laser cutter introduction"
- **THEN** "Take quiz" is shown instead of "Register"

#### Scenario: Register after passing
- **GIVEN** "Laser cutter introduction" requires the quiz "Laser safety" and "jdoe" passed it
- **WHEN** "jdoe" opens the event page of "Laser cutter introduction"
- **THEN** "Register" is shown
- **AND** "Laser safety" is shown as passed

### Requirement: Required quiz in the event form
For the options "All signed-in users can register" and "Only holders of selected roles can register" the event form SHALL offer "Required quiz" with no quiz (default) or one of the quizzes, searchable by name. For "No registration required" it SHALL be hidden. The event template form SHALL offer the same field.

#### Scenario: Choose a quiz
- **GIVEN** the quiz "Laser safety"
- **WHEN** the user selects "All signed-in users can register", chooses the required quiz "Laser safety" and saves
- **THEN** the event page names the quiz "Laser safety"
