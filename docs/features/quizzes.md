# Quizzes

A quiz checks knowledge before users take part, for example safety rules before a laser cutter introduction. Questions live in question pools; each quiz draws a number of random questions from one or more pools. An [event](events.md) can require a passed quiz for registration. Managing pools and quizzes needs the permission "Manage quizzes"; seeing the results of all users and deleting attempts needs "View quiz results". Every signed-in user can take a quiz.

## Question pools

**Quizzes** → **Question pools** lists the pools with their number of questions and the quizzes that draw from them. A pool holds questions of four types:

- **Single choice**: exactly one option is correct.
- **Multiple choice**: one or more options are correct; all of them must be chosen.
- **Ordering**: items are shown shuffled and must be put in the correct order, by dragging or with the move buttons.
- **Dropdown**: each item needs the correct choice from a shared list, for example materials and whether they may be cut.

A question is correct only if the whole answer is correct. Questions can be copied. A pool cannot be deleted while a quiz draws from it.

## Create a quiz

1. Choose **New quiz**.
2. Enter name and description.
3. Add pools and the number of questions to draw from each, for example 5 from "Laser basics" and 3 from "Fire safety".
4. Set the pass mark in percent (default 80 %).
5. Optionally limit the attempts, set a wait time after a failed attempt and how long a pass counts, each in minutes, hours or days.
6. Save.

The attempt limit counts the attempts since the last pass. A quiz cannot be deleted while an upcoming event requires it.

## Take a quiz

The quiz page shows the number of questions, the pass mark, your pass and how long it counts, your attempts out of the limit, for example 2/3, and your earlier attempts. **Start quiz** draws the questions; all of them are on one page and your answers are saved while you answer, so you can leave and continue later with the same questions. **Submit** asks for confirmation and names unanswered questions.

The result shows your score, the pass mark, passed or failed and which questions were correct or wrong with your answers. It does not show the correct answers. When you opened the quiz from an event, the result leads back to the event.

## Results

**Results** on the quiz page lists the attempts of all users, filtered by user and by passed, failed or open. An attempt shows the answers and the correct solution. Deleting an attempt, for example after a user reached the attempt limit, gives the attempt back. Changes to pools, questions and quizzes and deleted attempts are recorded in the [event log](event-log.md); quizzes can be included in [backups](backups.md).

## Rules

[Quizzes spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-quizzes/specs/quizzes/spec.md), [quiz management UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-quizzes/specs/quiz-management-ui/spec.md), [quiz UI spec](https://github.com/josxha/slotter/blob/main/openspec/changes/add-quizzes/specs/quiz-ui/spec.md).
