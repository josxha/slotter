## Purpose

Pages to manage question pools, questions and quizzes, and to view and delete attempts of all users.

## ADDED Requirements

### Requirement: Quizzes navigation entry
The navigation SHALL show "Quizzes" under the heading "Quizzes" to holders of "Manage quizzes" or "View quiz results". It SHALL open `/quizzes`. Others SHALL NOT see the entry and SHALL get the access denied page at `/quizzes`.

#### Scenario: Entry for result viewers
- **GIVEN** a user who holds only "View quiz results"
- **WHEN** the user opens `/quizzes`
- **THEN** the quiz list is shown
- **AND** the navigation has a "Quizzes" entry

#### Scenario: Without permission
- **GIVEN** a user who holds every permission but not "Manage quizzes" and not "View quiz results"
- **WHEN** the user opens `/quizzes`
- **THEN** the access denied page is shown

### Requirement: Quiz list
`/quizzes` SHALL list all quizzes sorted by name with name, number of questions, pass mark and number of users with a valid pass. A search field SHALL filter by name, case-insensitive. Holders of "Manage quizzes" SHALL get "New quiz", "Question pools" (opens `/quizzes/pools`) and per quiz edit and delete with confirmation. Holders of "View quiz results" SHALL get "Results" per quiz.

#### Scenario: List quizzes
- **GIVEN** quizzes "Resin safety" and "Laser safety"
- **WHEN** an authorized user opens `/quizzes`
- **THEN** "Laser safety" is listed first

#### Scenario: Result viewer cannot edit
- **GIVEN** a user who holds only "View quiz results"
- **WHEN** the user opens `/quizzes`
- **THEN** no "New quiz" and no "Question pools" is shown

### Requirement: Quiz form
`/quizzes/new` and `/quizzes/{id}/edit` SHALL offer name, description, pools with the number of questions each (rows can be added and removed; each row shows how many questions the pool has), pass mark in percent, attempt limit, wait time between attempts and pass validity. Wait time and validity SHALL be entered in minutes, hours or days. Empty optional fields SHALL mean no limit. Only holders of "Manage quizzes" SHALL access these pages.

#### Scenario: Save a quiz
- **GIVEN** the pool "Laser basics" with 8 questions
- **WHEN** the user enters "Laser safety", adds "Laser basics" with 5 questions, pass mark 80, attempt limit 3, wait time 1 hour and saves
- **THEN** the quiz list shows "Laser safety" with 5 questions and pass mark 80 %

### Requirement: Question pool list
`/quizzes/pools` SHALL list all pools sorted by name with name, number of questions and the quizzes that draw from them. It SHALL offer "New pool" and per pool open and delete with confirmation. Only holders of "Manage quizzes" SHALL access it.

#### Scenario: Pool with quizzes
- **GIVEN** the quiz "Laser safety" draws from the pool "Laser basics"
- **WHEN** an authorized user opens `/quizzes/pools`
- **THEN** "Laser basics" is listed with "Laser safety"

### Requirement: Question pool page
`/quizzes/pools/{id}` SHALL show the pool name (editable) and its questions with text and type. It SHALL offer "New question" and per question edit, copy and delete with confirmation. A search field SHALL filter questions by text, case-insensitive.

#### Scenario: Questions of a pool
- **GIVEN** the pool "Laser basics" with the single choice question "Which material must not be cut?"
- **WHEN** an authorized user opens the pool "Laser basics"
- **THEN** "Which material must not be cut?" is listed as single choice

### Requirement: Question form
The question form SHALL offer the text and the type. For single and multiple choice it SHALL offer options that can be added, removed and marked as correct; for ordering, items in their correct order that can be added, removed and reordered; for dropdown, choices and items, each item with its correct choice. Validation messages SHALL appear at the fields.

#### Scenario: Add a single choice question
- **WHEN** the user enters "Which material must not be cut?", chooses single choice, adds the options "PVC", "Plywood" and "Acrylic", marks "PVC" as correct and saves
- **THEN** the pool lists "Which material must not be cut?"

### Requirement: Results page
`/quizzes/{id}/results` SHALL list the attempts of the quiz, newest first, with user, start, submission, score and result. It SHALL filter by user and by result (passed, failed, open). Each attempt SHALL open the questions with the given and the correct answers and offer delete with confirmation. Only holders of "View quiz results" SHALL access it.

#### Scenario: Delete an attempt
- **GIVEN** "jdoe" failed an attempt of "Laser safety"
- **WHEN** a user who holds "View quiz results" opens the results of "Laser safety" and deletes the attempt of "jdoe"
- **THEN** the results of "Laser safety" list no attempt of "jdoe"

### Requirement: Localized quiz management pages
All labels of the quiz management pages SHALL be available in English and German.

#### Scenario: German quiz list
- **GIVEN** the UI language is German
- **WHEN** an authorized user opens `/quizzes`
- **THEN** all labels are German
