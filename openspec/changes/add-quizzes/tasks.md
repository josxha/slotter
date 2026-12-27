## 1. Domain and data

- [ ] 1.1 Entities, `ApplicationDbContext` configuration and migration for pools, questions, quizzes, quiz pools, attempts, `RequiredQuizId` on events and templates
- [ ] 1.2 `Slotter/Quizzes` domain rules: question validation per type, `QuizDraw`, `QuizScoring`, `QuizAttemptRules`, with unit tests
- [ ] 1.3 Permissions `ManageQuizzes`, `ViewQuizResults`, policy `ManageOrViewQuizzes`, category "Quizzes", resx
- [ ] 1.4 `QuizService`: pools, questions, quizzes (save, delete with checks), start/continue, save answers, submit, results, delete attempts, event log entries; tests
- [ ] 1.5 Valid pass check in `EventRegistrationService` and `WaitingListService`; required quiz in `EventService` and `EventTemplateService` (save, copy, create from template); tests
- [ ] 1.6 `QuizAttemptDeletionParticipant`; tests
- [ ] 1.7 Backup section quizzes, dependencies, format version and upgrade step; tests

## 2. UI

- [ ] 2.1 Navigation entry, `/quizzes` list, quiz form
- [ ] 2.2 `/quizzes/pools` list, pool page, question form per type (reorder with pointer and keyboard)
- [ ] 2.3 Quiz page, attempt page (answers saved on change, submit confirmation), result view
- [ ] 2.4 Results page with filters, attempt details, delete
- [ ] 2.5 Required quiz in event and template form; quiz state and "Take quiz" on the event page
- [ ] 2.6 resx en/de for all strings; bUnit tests for the pages

## 3. Acceptance tests and docs

- [ ] 3.1 Bind steps for the new and changed scenarios, list them in `covered-scenarios.txt`, run them locally
- [ ] 3.2 `docs/features/quizzes.md`, `docs/features/events.md`, `docs/get-started/privacy.md`, backups docs, README, `docs/index.md`, `docs/features/index.md`, decision log entry
- [ ] 3.3 Screenshots for the pull request
