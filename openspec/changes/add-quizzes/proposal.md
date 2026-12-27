## Why

Inductions need preparation, and nobody checks today whether participants know the basics before they come. Organizers use external quiz tools and check results by hand (issue #66).

## What Changes

- Question pools with questions of four types: single choice, multiple choice, ordering and dropdown (items answered by choosing from a list).
- Quizzes draw a set number of random questions from each of one or more pools, define a pass mark in percent and optionally how long a pass stays valid.
- Optional attempt limit and optional wait time between attempts (minutes, hours or days) against guessing by brute force.
- Users take quizzes, see their score and which questions they answered wrong, but not the correct answers. Each attempt draws new questions; an attempt that was started and not submitted is continued.
- New permissions "Manage quizzes" (pools, questions, quizzes) and "View quiz results" (attempts of all users; deleting attempts).
- An event with registration can require a quiz. Registering and joining the waiting list need a valid pass. Event templates carry the required quiz.
- Quizzes and attempts are part of a new backup section "quizzes".
- Not in this change: refresher requirements after a set time (#69), images and media in questions, text answers, translations of quiz texts, links to wiki pages.

## Capabilities

### New Capabilities

- `quizzes`: question pools, question types, quiz settings, drawing questions, attempts, scoring, pass validity, attempt limit and wait time, permissions, deleting attempts, deleted accounts, event log entries.
- `quiz-management-ui`: navigation entry, quiz list and form, pool and question pages, results page.
- `quiz-ui`: quiz page for users, taking a quiz, result of an attempt.

### Modified Capabilities

- `event-registration`: "Registration settings" gains an optional required quiz; new requirement "Required quiz" adds the pass to the conditions for registering.
- `event-registration-ui`: "Event page" shows the quiz requirement and its state; "Registration settings in the event form" offers the required quiz.
- `backups`: "Backup sections" and "Section dependencies" add the section quizzes.

## Impact

- Data model: tables for pools, questions, quizzes with pool selections, attempts; event and event template reference a quiz. EF Core migration; next free backup format version.
- New `Slotter/Quizzes` (domain rules for drawing and scoring, `QuizService`), `Permissions` (two permissions, new category "Quizzes"), `NavMenu.razor`, new pages, `EventRegistrationService`, `EventService`/`EventTemplateService`, event form and event page, backup sections, `IUserDeletionParticipant`, resx (en, de), event log types.
- Unit and bUnit tests, acceptance step bindings, `covered-scenarios.txt`.
- Docs: new `docs/features/quizzes.md`, `docs/features/events.md`, `docs/get-started/privacy.md` (attempts), `docs/get-started/backups.md` if it lists sections, README feature list, `docs/index.md` cards, `docs/features/index.md`, decision log.
