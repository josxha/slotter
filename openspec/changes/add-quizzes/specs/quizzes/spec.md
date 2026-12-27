## Purpose

Quizzes that check knowledge with questions drawn at random from question pools: pools, questions, quiz settings, attempts, scoring, pass validity and limits against guessing.

## ADDED Requirements

### Requirement: Quiz permissions
The permission "Manage quizzes" SHALL allow creating, changing and deleting question pools, questions and quizzes. The permission "View quiz results" SHALL allow viewing the attempts of all users and deleting attempts. Both SHALL be in the permission category "Quizzes". Taking a quiz SHALL need no permission.

#### Scenario: Results without managing
- **GIVEN** "assistant" holds "View quiz results" but not "Manage quizzes"
- **WHEN** "assistant" tries to change the quiz "Laser safety"
- **THEN** the change is rejected

### Requirement: Question pools
A question pool SHALL have a unique name (case-insensitive, 1–100 characters after trimming) and zero or more questions. Each question SHALL belong to exactly one pool. Deleting a pool SHALL delete its questions and SHALL be rejected while a quiz draws from it.

#### Scenario: Duplicate pool name
- **GIVEN** the pool "Laser basics"
- **WHEN** a pool "laser basics" is created
- **THEN** the save is rejected with a message at the name

#### Scenario: Pool used by a quiz
- **GIVEN** the quiz "Laser safety" draws from the pool "Laser basics"
- **WHEN** an authorized user deletes "Laser basics"
- **THEN** the deletion is rejected with "used by Laser safety"

### Requirement: Question data
A question SHALL have a text (1–1000 characters) and one type: single choice, multiple choice, ordering or dropdown. Texts of options, items and choices SHALL have 1–200 characters. Saving SHALL be rejected with a message at the field when a rule of the type is not met.

#### Scenario: Empty question text
- **WHEN** a question with an empty text is saved
- **THEN** the save is rejected with a message at the text

### Requirement: Single choice questions
A single choice question SHALL have 2–10 options, exactly one of them correct. It SHALL be answered correctly by choosing the correct option.

#### Scenario: Two correct options
- **WHEN** a single choice question with two correct options is saved
- **THEN** the save is rejected with a message at the options

### Requirement: Multiple choice questions
A multiple choice question SHALL have 2–10 options, at least one of them correct. It SHALL be answered correctly only by choosing exactly the correct options.

#### Scenario: One correct option missing
- **GIVEN** a multiple choice question with the correct options "Safety glasses" and "Closed lid"
- **WHEN** "jdoe" chooses only "Safety glasses"
- **THEN** the question counts as wrong

### Requirement: Ordering questions
An ordering question SHALL have 2–10 items in their correct order. It SHALL be answered correctly only by bringing all items into this order. Reordering SHALL work with pointer and keyboard.

#### Scenario: Correct order
- **GIVEN** an ordering question with the items "Switch on extraction", "Start job", "Wait for extraction" in this order
- **WHEN** "jdoe" submits the items in this order
- **THEN** the question counts as correct

### Requirement: Dropdown questions
A dropdown question SHALL have 2–10 choices and 1–10 items, each item with one correct choice. Each item SHALL be answered by choosing one of the choices. It SHALL be answered correctly only if every item has its correct choice.

#### Scenario: One item wrong
- **GIVEN** a dropdown question with the choices "Acrylic", "PVC" and "Plywood", item "Releases chlorine gas" with correct choice "PVC" and item "Safe to cut" with correct choice "Plywood"
- **WHEN** "jdoe" chooses "PVC" and "Acrylic"
- **THEN** the question counts as wrong

### Requirement: Quiz settings
A quiz SHALL have a unique name (case-insensitive, 1–100 characters after trimming), an optional description (at most 2000 characters), one or more pools each with a number of questions (at least 1, at most the questions in the pool when saving, together at most 100), a pass mark (1–100 %, default 80 %) and an optional pass validity (1 minute to 3650 days; none = valid forever).

#### Scenario: More questions than the pool has
- **GIVEN** the pool "Laser basics" has 8 questions
- **WHEN** a quiz is saved that draws 10 questions from "Laser basics"
- **THEN** the save is rejected with a message at the number of questions

#### Scenario: Quiz with two pools
- **WHEN** an authorized user saves the quiz "Laser safety" with 5 questions from "Laser basics", 3 from "Fire safety" and pass mark 75 %
- **THEN** the quiz "Laser safety" has 8 questions and pass mark 75 %

### Requirement: Attempt limits
A quiz SHALL have an optional attempt limit (1–100; none = unlimited) and an optional wait time between attempts (1 minute to 365 days; none = no wait). The limit SHALL count the attempts started after the user's last passed attempt. The wait time SHALL start when a failed attempt is submitted.

#### Scenario: Limit reached
- **GIVEN** the quiz "Laser safety" allows 3 attempts and "jdoe" failed 3 attempts
- **WHEN** "jdoe" tries to start the quiz
- **THEN** the start is rejected with "no attempts left"

#### Scenario: Wait time
- **GIVEN** the quiz "Laser safety" has a wait time of 1 hour and "jdoe" failed an attempt 20 minutes ago
- **WHEN** "jdoe" tries to start the quiz
- **THEN** the start is rejected with "next attempt in 40 minutes"

#### Scenario: New attempts after a pass expired
- **GIVEN** the quiz "Laser safety" allows 1 attempt and a pass validity of 365 days, and "jdoe" passed it 400 days ago
- **WHEN** "jdoe" starts the quiz
- **THEN** a new attempt is started

### Requirement: Start an attempt
Every signed-in user SHALL start an attempt of a quiz when the attempt limit and wait time allow it. Starting SHALL draw the set number of different questions at random from each pool, in random order, with options, items and choices in random order. An ordering question SHALL NOT be shown in its correct order. A pool with fewer questions than set SHALL give all its questions.

#### Scenario: Questions from each pool
- **GIVEN** the quiz "Laser safety" draws 5 questions from "Laser basics" and 3 from "Fire safety"
- **WHEN** "jdoe" starts the quiz
- **THEN** the attempt has 5 questions from "Laser basics" and 3 from "Fire safety"

### Requirement: One open attempt
A user SHALL have at most one open (started, not submitted) attempt per quiz. Starting again SHALL continue the open attempt with the same questions and the answers saved so far. Open attempts SHALL count towards the attempt limit.

#### Scenario: Continue after leaving
- **GIVEN** "jdoe" started the quiz "Laser safety" and left the page
- **WHEN** "jdoe" starts the quiz again
- **THEN** the attempt shows the same questions as before

### Requirement: Attempt content is kept
An attempt SHALL store the drawn questions with texts, options, items, choices and correct answers as they were when it started, and the given answers. Later changes or deletions of questions, pools or the quiz SHALL NOT change stored attempts or their results.

#### Scenario: Question changed later
- **GIVEN** "jdoe" passed an attempt with the question "Which material must not be cut?"
- **WHEN** an authorized user changes the correct option of this question
- **THEN** the attempt of "jdoe" still counts as passed

### Requirement: Submit and score an attempt
Submitting SHALL score each question as correct or wrong; an unanswered question SHALL count as wrong. The score SHALL be the share of correct questions in percent, rounded down to whole percent. The attempt SHALL pass if the score is at least the pass mark of the quiz when the attempt started.

#### Scenario: Pass mark reached
- **GIVEN** an attempt of a quiz with pass mark 75 % has 8 questions
- **WHEN** "jdoe" submits it with 6 correct answers
- **THEN** the attempt has score 75 % and is passed

#### Scenario: Unanswered question
- **GIVEN** an attempt with 4 questions
- **WHEN** "jdoe" submits it with 3 correct answers and one question unanswered
- **THEN** the attempt has score 75 %

### Requirement: Results for the user
After submitting, the user SHALL see the score, passed or failed and, per question, whether it was answered correctly, with their own answers. Correct answers SHALL NOT be shown. The user SHALL see their own submitted attempts of a quiz with time, score and result.

#### Scenario: Wrong answer shown without solution
- **WHEN** "jdoe" submits an attempt with a wrong answer to "Which material must not be cut?"
- **THEN** the result shows this question as wrong with the answer of "jdoe" and without the correct option

### Requirement: Valid pass
A user SHALL hold a valid pass of a quiz when they have a passed attempt of it that was submitted within the pass validity of the quiz at the time of the check (any passed attempt, if the quiz has no validity). Changing the validity SHALL apply to existing attempts.

#### Scenario: Pass expired
- **GIVEN** the quiz "Laser safety" has a pass validity of 365 days and "jdoe" passed it 400 days ago
- **WHEN** the system checks whether "jdoe" holds a valid pass of "Laser safety"
- **THEN** "jdoe" holds no valid pass

### Requirement: View attempts of all users
Holders of "View quiz results" SHALL see the attempts of a quiz from all users with user, start, submission, score and result, and per attempt the questions with the given and the correct answers.

#### Scenario: Results of a user
- **GIVEN** "jdoe" failed one attempt and passed one attempt of "Laser safety"
- **WHEN** a user who holds "View quiz results" views the attempts of "Laser safety"
- **THEN** both attempts of "jdoe" are listed with score and result

### Requirement: Delete attempts
Holders of "View quiz results" SHALL delete single attempts. A deleted attempt SHALL no longer count towards the attempt limit, wait time or valid pass. Registrations made with a deleted pass SHALL remain.

#### Scenario: Another try after the limit
- **GIVEN** the quiz "Laser safety" allows 3 attempts and "jdoe" failed 3 attempts
- **WHEN** "assistant" deletes the last attempt of "jdoe"
- **THEN** "jdoe" can start the quiz

### Requirement: Delete a quiz
Holders of "Manage quizzes" SHALL delete a quiz. Deleting SHALL delete its attempts and SHALL be rejected while a scheduled event that has not ended requires it. Ended events and event templates that require the quiz SHALL no longer require a quiz.

#### Scenario: Quiz required by an upcoming event
- **GIVEN** the upcoming event "Laser cutter introduction" requires the quiz "Laser safety"
- **WHEN** an authorized user deletes "Laser safety"
- **THEN** the deletion is rejected with "required by Laser cutter introduction"

### Requirement: Attempts of deleted accounts
Deleting an account SHALL delete its attempts.

#### Scenario: Participant deleted
- **GIVEN** "jdoe" has two attempts of "Laser safety"
- **WHEN** the account "jdoe" is deleted
- **THEN** "Laser safety" has no attempts

### Requirement: Event log entries for quizzes
Creating, changing and deleting pools, questions and quizzes, and deleting attempts SHALL be recorded in the event log with the acting user. Starting and submitting attempts SHALL NOT be recorded there.

#### Scenario: Attempt deleted
- **WHEN** "assistant" deletes an attempt of "jdoe" for "Laser safety"
- **THEN** the event log shows that "assistant" deleted an attempt of "jdoe" for "Laser safety"
