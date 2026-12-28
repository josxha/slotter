## Context

Events already have registration rules (`EventRegistrationRules`, `EventRegistrationService`, `WaitingListService`) and templates that copy the registration settings. Backups are table lists per section (`BackupCatalog`), format version 21. Reordering with pointer and keyboard exists in `ResourceOptionEdit.razor` (`MudDropContainer` plus move buttons).

## Goals / Non-Goals

**Goals:**
- Drawing and scoring as pure domain rules in `Slotter/Quizzes`, unit-tested without EF Core.
- Attempts that stay readable after questions change or are deleted.
- No way to read correct answers before or after submitting, except for holders of "View quiz results".

**Non-Goals:**
- Time limit per attempt, partial credit per question, question weights.
- Refresher requirements (#69), media in questions, text answers, translations of quiz texts, wiki links.

## Decisions

1. **Data model.** `QuestionPools`, `QuizQuestions` (pool, type, text, `Parts` and `Choices` as JSON), `Quizzes`, `QuizPools` (quiz, pool, position, count), `QuizAttempts` (quiz, user, started, submitted, score, passed, pass mark, `Questions` as JSON). `Events.RequiredQuizId` and `EventTemplates.RequiredQuizId` (nullable, `SET NULL` on delete).
   - Question content as JSON (options with correct flags, ordered items, choices with items) instead of one table per type: the four types differ in shape, are always read and written whole and never queried by option. Alternative: tables per type; more joins and migrations for each new type.
   - Attempt content is a JSON snapshot of the drawn questions in shown order, with the shuffled options and the given answers. Keeps attempts independent of later edits (spec "Attempt content is kept") without copying rows.

2. **Domain rules.** `QuizRules` validates pools, questions and quizzes. `QuizAttemptRules` draws (seeded `Random` passed in; per pool without repetition, shuffles questions, options and choices, swaps two items of an ordering question that would show in the correct order), scores (correct/wrong per type, score rounded down) and decides attempt limit, wait time and valid pass from a list of attempts and a time. `QuizService` loads data, calls the rules and saves.

3. **Concurrency.** Starting an attempt runs check and insert in one transaction under `WriteLock`, so two tabs cannot create two open attempts or exceed the limit. A partial unique index on (quiz, user) where `Submitted` is null backs this up. Registration and waiting-list join check the valid pass inside their existing transaction.

4. **Saving answers.** The attempt page saves the answers of a question when it changes (debounced for ordering), so a reload continues with them. Submitting saves and scores in one transaction; a submitted attempt rejects further answers.

5. **Correct answers never reach the browser of the taker.** The attempt page gets a view model without correct flags; the result view gets correct/wrong per question only. Server-side Blazor keeps the model on the server, but the view model also keeps it out of rendered markup.

6. **Quiz page URL.** `/quizzes/{id}` for takers, management at `/quizzes` (list), `/quizzes/new`, `/quizzes/{id}/edit`, `/quizzes/{id}/results`, `/quizzes/pools`, `/quizzes/pools/{id}`. The event page links with `?event={id}`; the quiz page shows the way back only for an event that requires this quiz.

7. **Permissions.** `ManageQuizzes`, `ViewQuizResults` in a new category "Quizzes". `/quizzes` uses a combined policy `ManageOrViewQuizzes`, like `ManageOrRestoreBackups`.

8. **Backups.** New section `Quizzes` with the five tables, depending on users; events depend on quizzes. Next free format version with an upgrade step that adds the empty section and the null columns.

9. **Account deletion.** `QuizAttemptDeletionParticipant` deletes the attempts of the account.

## Risks / Trade-offs

- [Pools smaller than the set count after questions are deleted] → draw all available questions; the quiz list shows the questions a quiz draws today.
- [Brute force by many accounts or by deleting own attempts] → attempts cannot be deleted by takers; account creation limits are out of scope.
- [JSON content cannot be checked by the database] → validated by the domain rules on save; covered by unit tests per type.
- [Other open pull requests take the same migration, backup format and decision numbers] → whichever merges later takes the next free ones.

## Migration Plan

One EF Core migration adds the tables and the nullable columns; no data migration. Rollback: restore the backup taken before the update (no downgrade).
