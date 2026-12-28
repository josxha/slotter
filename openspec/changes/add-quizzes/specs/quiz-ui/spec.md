## Purpose

The quiz page where signed-in users take a quiz, continue an attempt and see their results.

## ADDED Requirements

### Requirement: Quiz page
`/quizzes/{id}` SHALL be open to every signed-in user. It SHALL show name, description, number of questions, pass mark, the user's valid pass with its end (if any), the attempt count, the time of the next possible attempt and the user's submitted attempts with number, time, score and result. It SHALL offer "Start quiz", or "Continue quiz" for an open attempt, when an attempt is possible. Holders of "Manage quizzes" SHALL also get "Edit"; holders of "View quiz results", "Results".

#### Scenario: Visitor
- **WHEN** a visitor who is not signed in opens the quiz page of "Laser safety"
- **THEN** the sign-in page is shown

### Requirement: Attempt count
With an attempt limit, the quiz page SHALL show the attempts since the last pass out of the limit (e.g. "3/3"). Listed attempts SHALL be numbered from 1 after each pass, out of the limit if there is one (e.g. "Attempt 2/3"). When no attempt is left, the page SHALL offer no "Start quiz" and show no further hint.

#### Scenario: No attempts left
- **GIVEN** the quiz "Laser safety" allows 3 attempts and "jdoe" failed 3 attempts
- **WHEN** "jdoe" opens the quiz page of "Laser safety"
- **THEN** the attempts show "3/3" and "Start quiz" is not offered
- **AND** the attempts of "jdoe" are listed as "Attempt 1/3", "Attempt 2/3" and "Attempt 3/3"

### Requirement: Take a quiz
An attempt SHALL show all its questions on one page with the question number and total. Single choice SHALL be answered by choosing one option, multiple choice by choosing any options, ordering by moving items (also with the keyboard) and dropdown by choosing a choice per item. Answers SHALL be saved while answering. "Submit" SHALL ask for confirmation and name the unanswered questions.

#### Scenario: Submit with an unanswered question
- **GIVEN** "jdoe" answered 7 of 8 questions of an attempt
- **WHEN** "jdoe" selects "Submit"
- **THEN** the confirmation names the unanswered question

#### Scenario: Answers survive a reload
- **GIVEN** "jdoe" answered the first question of an attempt
- **WHEN** "jdoe" reloads the page and continues the quiz
- **THEN** the first question shows the answer of "jdoe"

### Requirement: Attempt result
After submitting, the page SHALL show score, pass mark, passed or failed, each question marked correct or wrong with the user's answers, and the end of the pass validity if passed. When the quiz page was opened from an event, it SHALL offer to return to that event.

#### Scenario: Passed and back to the event
- **GIVEN** "jdoe" opened the quiz "Laser safety" from the event "Laser cutter introduction"
- **WHEN** "jdoe" submits an attempt with enough correct answers
- **THEN** "Passed" is shown with a link back to "Laser cutter introduction"

### Requirement: Localized quiz pages
All labels of the quiz page, attempts and results SHALL be available in English and German.

#### Scenario: German quiz page
- **GIVEN** the UI language is German
- **WHEN** "jdoe" opens the quiz page of "Laser safety"
- **THEN** all labels are German
