using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Components.Pages.Events;
using Slotter.Components.Pages.Quizzes;
using Slotter.Data;
using Slotter.Events;
using Slotter.Quizzes;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Components;

/// <summary>Pools, questions, quiz form, taking a quiz and results (quiz-management-ui, quiz-ui, event-registration-ui).</summary>
public sealed class QuizPagesTests : PageTestContext
{
    private ApplicationUser _manager = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        UseOnRendererSide<EventActions>();
        await App.CreateUserAsync("admin");
        _manager = await App.CreateUserAsync("manager", Permissions.ManageQuizzes, Permissions.ViewQuizResults, Permissions.ManageEvents);
    }

    private async Task<int> PoolAsync(string name, int questions)
    {
        var manager = AccessControlFixture.Principal(_manager);
        var pool = await WithAsync<QuizService, QuizResult>(s => s.SavePoolAsync(manager, 0, name));
        for (var i = 1; i <= questions; i++)
        {
            var text = $"Question {i}";
            Assert.True((await WithAsync<QuizService, QuizResult>(s => s.SaveQuestionAsync(manager, new QuizQuestion
            {
                PoolId = pool.Id, Type = QuizQuestionType.SingleChoice, Text = text, Parts = [new("Right", true), new("Wrong")],
            }))).Succeeded);
        }

        return pool.Id;
    }

    private async Task<int> QuizAsync(string name, int poolId, int count, Action<Quiz>? configure = null)
    {
        var quiz = new Quiz { Name = name, PassMark = 50 };
        configure?.Invoke(quiz);
        var result = await WithAsync<QuizService, QuizResult>(s => s.SaveAsync(AccessControlFixture.Principal(_manager), quiz, [new QuizPoolInput(poolId, count)]));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id;
    }

    private async Task<int> EventAsync(int quizId)
    {
        var start = Monday.AddDays(1).AddHours(13);
        var input = new EventInput("Laser introduction", null, start, start.AddHours(2), 8, null, _manager.Id, [],
            new EventRegistrationInput(true, RequiredQuizId: quizId));
        var result = await WithAsync<EventService, EventResult>(s => s.SaveAsync(AccessControlFixture.Principal(_manager), null, null, input, null));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Pool_and_question_are_created_in_the_forms()
    {
        await ActAsAsync(_manager);
        var pool = RenderPage<PoolPage>();
        await FillAsync(pool, "Name", "Laser basics");
        await ClickAsync(pool, "Save");
        var poolId = await DbAsync(db => db.QuestionPools.Select(p => p.Id).SingleAsync());
        pool.WaitForAssertion(() => Assert.EndsWith($"/quizzes/pools/{poolId}", Navigation.Uri));

        var form = RenderPage<QuestionEdit>(p => p.Add(x => x.PoolId, poolId));
        form.WaitForElement("[data-testid='question-text']");
        await ClickAsync(form, "Save");
        form.WaitForAssertion(() => Assert.Contains("Enter a text.", form.Markup));
        await FillAsync(form, "Question", "Which glasses protect against the laser?");
        await FillAsync(form, "Option 1", "Safety glasses");
        await FillAsync(form, "Option 2", "Sunglasses");
        await ChooseAsync(form, "Correct", 1);
        await ClickAsync(form, "Save");
        form.WaitForAssertion(() => Assert.EndsWith($"/quizzes/pools/{poolId}", Navigation.Uri));
        var question = await DbAsync(db => db.QuizQuestions.AsNoTracking().SingleAsync());
        Assert.Equal([("Safety glasses", false), ("Sunglasses", true)], question.Parts.Select(p => (p.Text, p.Correct)));

        var page = RenderPage<PoolPage>(p => p.Add(x => x.Id, poolId));
        page.WaitForAssertion(() => Assert.Contains("Which glasses protect against the laser?", page.Find("[data-testid='questions']").TextContent));
        var list = RenderPage<PoolList>();
        list.WaitForAssertion(() => Assert.Contains("Laser basics", list.Markup));
    }

    [Fact]
    public async Task Quiz_form_saves_pools_and_settings()
    {
        var poolId = await PoolAsync("Laser basics", 3);
        await ActAsAsync(_manager);
        var form = RenderPage<QuizEdit>();
        form.WaitForElement("[data-testid='quiz-name']");
        await FillAsync(form, "Name", "Laser safety");
        await FillAsync(form, "Questions", "4");
        await ClickAsync(form, "Save");
        form.WaitForAssertion(() => Assert.Contains("Enter a number from 1 to the number of questions in the pool.", form.Markup));
        await FillAsync(form, "Questions", "2");
        await FillAsync(form, "Attempt limit", "3");
        await ClickAsync(form, "Save");
        form.WaitForAssertion(() => Assert.EndsWith("/quizzes", Navigation.Uri));

        var quiz = await DbAsync(db => db.Quizzes.AsNoTracking().Include(q => q.Pools).SingleAsync());
        Assert.Equal(("Laser safety", 80, (int?)3), (quiz.Name, quiz.PassMark, quiz.AttemptLimit));
        Assert.Equal((poolId, 2), (quiz.Pools.Single().PoolId, quiz.Pools.Single().QuestionCount));
        var list = RenderPage<QuizList>();
        list.WaitForAssertion(() => Assert.Contains("Laser safety", list.Find("[data-testid='quizzes']").TextContent));
    }

    [Fact]
    public async Task Taking_a_quiz_from_an_event_leads_back_to_it()
    {
        var quizId = await QuizAsync("Laser safety", await PoolAsync("Laser basics", 2), 2, q => q.ValidityMinutes = 60);
        var eventId = await EventAsync(quizId);
        await SignInAsync("jdoe", Permissions.BookResources);

        var eventPage = RenderPage<EventPage>(p => p.Add(x => x.Id, eventId));
        eventPage.WaitForElement("[data-testid='take-quiz']");
        Assert.Contains("Not passed", eventPage.Markup);

        Navigation.NavigateTo($"quizzes/{quizId}?event={eventId}");
        var quizPage = RenderPage<QuizPage>(p => p.Add(x => x.Id, quizId));
        quizPage.WaitForElement("[data-testid='start-quiz']");
        Assert.Equal($"events/{eventId}", quizPage.Find("a[aria-label='Back to Laser introduction']").GetAttribute("href"));
        await ClickAsync(quizPage, "Start quiz");
        var attemptId = await DbAsync(db => db.QuizAttempts.Select(a => a.Id).SingleAsync());
        quizPage.WaitForAssertion(() => Assert.EndsWith($"/quizzes/{quizId}/attempts/{attemptId}?event={eventId}", Navigation.Uri));

        var attempt = RenderPage<AttemptPage>(p => p.Add(x => x.QuizId, quizId).Add(x => x.Id, attemptId));
        attempt.WaitForAssertion(() => Assert.Equal(2, attempt.FindAll("[data-testid='question']").Count));
        Assert.Contains("Question 1 of 2", attempt.Markup);
        await ChooseAsync(attempt, "Right", 0);
        await EventuallyAsync(async () => (await DbAsync(db => db.QuizAttempts.AsNoTracking().SingleAsync())).Questions[0].Answer is not null);

        var submit = ClickAsync(attempt, "Submit");
        Dialogs!.WaitForAssertion(() => Assert.Contains("Unanswered questions: 2.", Dialogs.Markup));
        await AnswerDialogAsync("Cancel");
        await submit;
        await ChooseAsync(attempt, "Right", 1);
        submit = ClickAsync(attempt, "Submit");
        await AnswerDialogAsync("Submit");
        await submit;
        attempt.WaitForElement("[data-testid='attempt-result']");
        Assert.Contains("Passed", attempt.Find("[data-testid='attempt-result']").TextContent);
        Assert.Equal($"events/{eventId}", attempt.Find("[data-testid='back-to-event']").GetAttribute("href"));
        Assert.Equal(2, attempt.FindAll("[data-testid='question-result']").Count(c => c.TextContent.Trim() == "Correct"));
    }

    [Fact]
    public async Task Quiz_page_without_attempts_left()
    {
        var quizId = await QuizAsync("Laser safety", await PoolAsync("Laser basics", 1), 1, q => q.AttemptLimit = 1);
        var jdoe = await SignInAsync("jdoe");
        var start = await WithAsync<QuizService, QuizStartResult>(s => s.StartAsync(User, quizId));
        Assert.True(await WithAsync<QuizService, bool>(s => s.SubmitAsync(User, start.AttemptId)));

        var page = RenderPage<QuizPage>(p => p.Add(x => x.Id, quizId));
        page.WaitForElement("[data-testid='start-problem']");
        Assert.Contains("No attempts left", page.Find("[data-testid='start-problem']").TextContent);
        Assert.Empty(page.FindAll("[data-testid='start-quiz']"));
        Assert.Single(page.FindAll("[data-testid='own-attempts'] tbody tr"));

        await ActAsAsync(_manager);
        var results = RenderPage<QuizResults>(p => p.Add(x => x.Id, quizId));
        results.WaitForElement("[data-testid='results']");
        Assert.Contains("jdoe", results.Find("[data-testid='results']").TextContent);
        var delete = ClickAsync(results, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;
        results.WaitForAssertion(() => Assert.Contains("No attempts.", results.Markup));
        Assert.False(await DbAsync(db => db.QuizAttempts.AnyAsync(a => a.UserId == jdoe.Id)));
    }

    [Fact]
    public async Task Result_viewers_see_the_solution_of_other_attempts()
    {
        var quizId = await QuizAsync("Laser safety", await PoolAsync("Laser basics", 1), 1);
        await SignInAsync("jdoe");
        var start = await WithAsync<QuizService, QuizStartResult>(s => s.StartAsync(User, quizId));
        Assert.True(await WithAsync<QuizService, bool>(s => s.SubmitAsync(User, start.AttemptId)));

        await ActAsAsync(_manager);
        var attempt = RenderPage<AttemptPage>(p => p.Add(x => x.QuizId, quizId).Add(x => x.Id, start.AttemptId));
        attempt.WaitForElement("[data-testid='solution']");
        Assert.Contains("Right", attempt.Find("[data-testid='solution']").TextContent);
        Assert.Contains("Failed", attempt.Find("[data-testid='attempt-result']").TextContent);
        Assert.Contains("jdoe", attempt.Find("[data-testid='attempt-result']").TextContent);
        Assert.Empty(attempt.FindAll("[data-testid='submit-quiz']"));

        var wrong = RenderPage<AttemptPage>(p => p.Add(x => x.QuizId, quizId + 1).Add(x => x.Id, start.AttemptId));
        wrong.WaitForAssertion(() => Assert.Contains("The attempt was not found.", wrong.Markup));
    }

    [Fact]
    public void Unanswered_questions_follow_the_rules() =>
        Assert.Equal([true, false, true, false, true],
        [
            AttemptPage.IsAnswered(QuizQuestionType.Ordering, null, 3),
            AttemptPage.IsAnswered(QuizQuestionType.Dropdown, [0, -1], 2),
            AttemptPage.IsAnswered(QuizQuestionType.Dropdown, [0, 1], 2),
            AttemptPage.IsAnswered(QuizQuestionType.SingleChoice, null, 2),
            AttemptPage.IsAnswered(QuizQuestionType.MultipleChoice, [1], 2),
        ]);
}
