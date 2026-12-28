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
        page.WaitForAssertion(() => Assert.Equal("1/1", page.Find("[data-testid='attempt-count']").TextContent));
        Assert.Empty(page.FindAll("[data-testid='start-quiz']"));
        Assert.Empty(page.FindAll("[data-testid='start-problem']"));
        Assert.Equal("1/1", page.Find("[data-testid='attempt-number']").TextContent);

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

    private async Task<int> MixedPoolAsync()
    {
        var manager = AccessControlFixture.Principal(_manager);
        var pool = await WithAsync<QuizService, QuizResult>(s => s.SavePoolAsync(manager, 0, "Materials"));
        QuizQuestion[] questions =
        [
            new() { PoolId = pool.Id, Type = QuizQuestionType.MultipleChoice, Text = "Which may be cut?", Parts = [new("Wood", true), new("Acrylic", true), new("PVC")] },
            new() { PoolId = pool.Id, Type = QuizQuestionType.Ordering, Text = "Order the steps", Parts = [new("Focus"), new("Close lid"), new("Start")] },
            new()
            {
                PoolId = pool.Id, Type = QuizQuestionType.Dropdown, Text = "May it be cut?", Parts = [new("Plywood", Choice: 0), new("Vinyl", Choice: 1)],
                Choices = ["Yes", "No"],
            },
        ];
        foreach (var question in questions)
        {
            Assert.True((await WithAsync<QuizService, QuizResult>(s => s.SaveQuestionAsync(manager, question))).Succeeded);
        }

        return pool.Id;
    }

    [Fact]
    public async Task Ordering_dropdown_and_multiple_choice_questions_are_edited()
    {
        var poolId = (await WithAsync<QuizService, QuizResult>(s => s.SavePoolAsync(AccessControlFixture.Principal(_manager), 0, "Laser basics"))).Id;
        await ActAsAsync(_manager);

        var form = RenderPage<QuestionEdit>(p => p.Add(x => x.PoolId, poolId));
        form.WaitForElement("[data-testid='question-text']");
        await FillAsync(form, "Question", "Order the steps");
        await ChooseAsync(form, "Ordering");
        await FillAsync(form, "Item 1", "Start");
        await FillAsync(form, "Item 2", "Focus");
        await ClickAsync(form, "Add item");
        await FillAsync(form, "Item 3", "Close lid");
        await ClickAsync(form, "Move \"Close lid\" up");
        await ClickAsync(form, "Move \"Start\" down");
        await ClickAsync(form, "Save");
        form.WaitForAssertion(() => Assert.EndsWith($"/quizzes/pools/{poolId}", Navigation.Uri));
        var ordering = await DbAsync(db => db.QuizQuestions.AsNoTracking().SingleAsync());
        Assert.Equal(["Close lid", "Start", "Focus"], ordering.Parts.Select(p => p.Text));

        Navigation.NavigateTo("quizzes");
        var edit = RenderPage<QuestionEdit>(p => p.Add(x => x.PoolId, poolId).Add(x => x.Id, ordering.Id));
        edit.WaitForAssertion(() => Assert.Equal("Close lid", Field(edit, "Item 1").GetAttribute("value")));
        await ChooseAsync(edit, "Dropdown");
        await ClickAsync(edit, "Add choice");
        await ClickAsync(edit, "Add choice");
        await FillAsync(edit, "Choice 1", "Yes");
        await FillAsync(edit, "Choice 2", "No");
        await ClickAsync(edit, "Add choice");
        await edit.InvokeAsync(() => edit.FindAll("button").Last(b => b.GetAttribute("aria-label") == "Remove choice").ClickAsync(new()));
        await edit.InvokeAsync(() => edit.FindAll("button").Last(b => b.GetAttribute("aria-label") == "Remove").ClickAsync(new()));
        edit.WaitForAssertion(() => Assert.Equal(2, edit.FindAll("[data-testid='part-row']").Count));
        await SelectAsync(edit, "Correct choice", "Yes", 0);
        await SelectAsync(edit, "Correct choice", "No", 1);
        await ClickAsync(edit, "Save");
        edit.WaitForAssertion(() => Assert.True(Navigation.Uri.EndsWith($"/quizzes/pools/{poolId}"), edit.Markup));
        var dropdown = await DbAsync(db => db.QuizQuestions.AsNoTracking().SingleAsync());
        Assert.Equal(QuizQuestionType.Dropdown, dropdown.Type);
        Assert.Equal(["Yes", "No"], dropdown.Choices);
        Assert.Equal([(int?)0, 1], dropdown.Parts.Select(p => p.Choice));

        Navigation.NavigateTo($"quizzes/pools/{poolId}/questions/new?copy={dropdown.Id}");
        var copy = RenderPage<QuestionEdit>(p => p.Add(x => x.PoolId, poolId));
        copy.WaitForAssertion(() => Assert.Equal("Close lid", Field(copy, "Item 1").GetAttribute("value")));
        await ChooseAsync(copy, "Multiple choice");
        await ChooseAsync(copy, "Correct", 0);
        await ChooseAsync(copy, "Correct", 1);
        await ClickAsync(copy, "Save");
        copy.WaitForAssertion(() => Assert.EndsWith($"/quizzes/pools/{poolId}", Navigation.Uri));
        var multiple = await DbAsync(db => db.QuizQuestions.AsNoTracking().SingleAsync(q => q.Type == QuizQuestionType.MultipleChoice));
        Assert.Equal([true, true], multiple.Parts.Select(p => p.Correct));
    }

    [Fact]
    public async Task Ordering_dropdown_and_multiple_choice_questions_are_answered()
    {
        var quizId = await QuizAsync("Laser safety", await MixedPoolAsync(), 3);
        var jdoe = await SignInAsync("jdoe", Permissions.BookResources);
        var start = await WithAsync<QuizService, QuizStartResult>(s => s.StartAsync(AccessControlFixture.Principal(jdoe), quizId));

        var page = RenderPage<AttemptPage>(p => p.Add(x => x.QuizId, quizId).Add(x => x.Id, start.AttemptId));
        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll("[data-testid='question']").Count));
        await ChooseAsync(page, "Wood");
        await ChooseAsync(page, "Acrylic");
        await ChooseAsync(page, "Acrylic");
        await ChooseAsync(page, "Acrylic");
        var down = page.FindAll("[data-testid='order-item'] button").First(b => b.GetAttribute("aria-label")!.EndsWith("down") && !b.HasAttribute("disabled"));
        await page.InvokeAsync(() => down.ClickAsync(new()));
        await SelectAsync(page, "Plywood", "Yes");
        await SelectAsync(page, "Vinyl", "No");
        await EventuallyAsync(async () => (await DbAsync(db => db.QuizAttempts.AsNoTracking().SingleAsync())).Questions.All(q => q.Answer is not null));

        var submit = ClickAsync(page, "Submit");
        await AnswerDialogAsync("Submit");
        await submit;
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid='attempt-result']")));
        Assert.Equal(3, page.FindAll("[data-testid='question-result']").Count);
        var attempt = await DbAsync(db => db.QuizAttempts.AsNoTracking().SingleAsync());
        Assert.True(attempt.Questions.Single(q => q.Type == QuizQuestionType.MultipleChoice).Correct);
        Assert.True(attempt.Questions.Single(q => q.Type == QuizQuestionType.Dropdown).Correct);

        await ActAsAsync(_manager);
        var viewer = RenderPage<AttemptPage>(p => p.Add(x => x.QuizId, quizId).Add(x => x.Id, start.AttemptId));
        viewer.WaitForAssertion(() => Assert.Equal(3, viewer.FindAll("[data-testid='solution']").Count));
        var solutions = viewer.FindAll("[data-testid='solution']").Select(s => s.TextContent).ToList();
        Assert.Contains(solutions, s => s.Contains("Focus → Close lid → Start"));
        Assert.Contains(solutions, s => s.Contains("Plywood: Yes") && s.Contains("Vinyl: No"));
        Assert.Contains(solutions, s => s.Contains("Wood, Acrylic") || s.Contains("Acrylic, Wood"));
    }

    [Fact]
    public async Task Open_attempts_of_others_are_shown_to_result_viewers()
    {
        var quizId = await QuizAsync("Laser safety", await PoolAsync("Laser basics", 2), 2);
        var jdoe = await SignInAsync("jdoe", Permissions.BookResources);
        var start = await WithAsync<QuizService, QuizStartResult>(s => s.StartAsync(AccessControlFixture.Principal(jdoe), quizId));

        await ActAsAsync(_manager);
        var page = RenderPage<AttemptPage>(p => p.Add(x => x.QuizId, quizId).Add(x => x.Id, start.AttemptId));
        page.WaitForAssertion(() => Assert.Contains("jdoe", page.Markup));
        Assert.Empty(page.FindAll("[data-testid='submit-quiz']"));
        Assert.Equal(2, page.FindAll("[data-testid='solution']").Count);
    }

    [Fact]
    public async Task Pools_questions_quizzes_and_attempts_are_deleted_after_confirmation()
    {
        var used = await PoolAsync("Laser basics", 2);
        var unused = await PoolAsync("Fire safety", 1);
        var quizId = await QuizAsync("Laser safety", used, 2);
        var jdoe = await SignInAsync("jdoe", Permissions.BookResources);
        var start = await WithAsync<QuizService, QuizStartResult>(s => s.StartAsync(AccessControlFixture.Principal(jdoe), quizId));
        Assert.True(await WithAsync<QuizService, bool>(s => s.SubmitAsync(AccessControlFixture.Principal(jdoe), start.AttemptId)));
        await ActAsAsync(_manager);

        var results = RenderPage<QuizResults>(p => p.Add(x => x.Id, quizId));
        results.WaitForAssertion(() => Assert.Contains("jdoe", results.Find("[data-testid='results']").TextContent));
        await SelectAsync(results, "Result", "Passed");
        results.WaitForAssertion(() => Assert.DoesNotContain("jdoe", results.Markup));
        await SelectAsync(results, "Result", "Failed");
        results.WaitForAssertion(() => Assert.Contains("jdoe", results.Find("[data-testid='results']").TextContent));
        var deleteAttempt = ClickAsync(results, "Delete");
        await AnswerDialogAsync("Delete");
        await deleteAttempt;
        Assert.Contains("Attempt deleted.", StatusMessages());
        Assert.Equal(0, await DbAsync(db => db.QuizAttempts.CountAsync()));

        var pool = RenderPage<PoolPage>(p => p.Add(x => x.Id, unused));
        pool.WaitForAssertion(() => Assert.Contains("Question 1", pool.Find("[data-testid='questions']").TextContent));
        var deleteQuestion = ClickAsync(pool, "Delete");
        await AnswerDialogAsync("Delete");
        await deleteQuestion;
        Assert.Contains("Question deleted.", StatusMessages());

        var pools = RenderPage<PoolList>();
        pools.WaitForAssertion(() => Assert.Contains("Fire safety", pools.Markup));
        var deletePool = pools.InvokeAsync(() => pools.FindAll("tr").Single(r => r.TextContent.Contains("Fire safety")).QuerySelector("button[aria-label='Delete']")!.ClickAsync(new()));
        await AnswerDialogAsync("Delete");
        await deletePool;
        Assert.Contains("\"Fire safety\" deleted.", StatusMessages());

        var quizzes = RenderPage<QuizList>();
        quizzes.WaitForAssertion(() => Assert.Contains("Laser safety", quizzes.Find("[data-testid='quizzes']").TextContent));
        var deleteQuiz = ClickAsync(quizzes, "Delete");
        await AnswerDialogAsync("Delete");
        await deleteQuiz;
        Assert.Contains("\"Laser safety\" deleted.", StatusMessages());
        Assert.Equal(0, await DbAsync(db => db.Quizzes.CountAsync()));
    }

    [Fact]
    public async Task Unknown_ids_show_not_found()
    {
        await ActAsAsync(_manager);
        var quiz = RenderPage<QuizPage>(p => p.Add(x => x.Id, 999));
        quiz.WaitForAssertion(() => Assert.Contains("The quiz was not found.", quiz.Markup));
        var edit = RenderPage<QuizEdit>(p => p.Add(x => x.Id, 999));
        edit.WaitForAssertion(() => Assert.Contains("The quiz was not found.", edit.Markup));
        var results = RenderPage<QuizResults>(p => p.Add(x => x.Id, 999));
        results.WaitForAssertion(() => Assert.Contains("The quiz was not found.", results.Markup));
        var pool = RenderPage<PoolPage>(p => p.Add(x => x.Id, 999));
        pool.WaitForAssertion(() => Assert.Contains("The question pool was not found.", pool.Markup));
        var question = RenderPage<QuestionEdit>(p => p.Add(x => x.PoolId, 999).Add(x => x.Id, 999));
        question.WaitForAssertion(() => Assert.Contains("The question was not found.", question.Markup));
    }

    [Fact]
    public async Task Quiz_form_rejects_a_pool_added_twice()
    {
        await ActAsAsync(_manager);
        var empty = RenderPage<QuizEdit>();
        empty.WaitForAssertion(() => Assert.Contains("No question pools selected.", empty.Markup));

        await PoolAsync("Laser basics", 2);
        Navigation.NavigateTo("quizzes");
        var form = RenderPage<QuizEdit>();
        form.WaitForElement("[data-testid='quiz-name']");
        await FillAsync(form, "Name", "Laser safety");
        await ClickAsync(form, "Add question pool");
        await SelectAsync(form, "Question pool", "Laser basics (2 questions)", 1);
        await ClickAsync(form, "Save");
        form.WaitForAssertion(() => Assert.Contains("Each question pool can be added only once.", form.Markup));
        await form.InvokeAsync(() => form.FindAll("button").Last(b => b.GetAttribute("aria-label") == "Remove question pool").ClickAsync(new()));
        form.WaitForAssertion(() => Assert.Single(form.FindAll("[data-testid='pool-row']")));
        await ClickAsync(form, "Save");
        form.WaitForAssertion(() => Assert.EndsWith("/quizzes", Navigation.Uri));
    }

    [Fact]
    public async Task Quiz_page_shows_description_wait_time_and_management_links()
    {
        var quizId = await QuizAsync("Laser safety", await PoolAsync("Laser basics", 2), 2, q =>
        {
            q.Description = "Rules for the laser cutter.";
            q.WaitMinutes = 60;
        });
        var manager = AccessControlFixture.Principal(_manager);
        var start = await WithAsync<QuizService, QuizStartResult>(s => s.StartAsync(manager, quizId));
        Assert.True(await WithAsync<QuizService, bool>(s => s.SubmitAsync(manager, start.AttemptId)));
        await ActAsAsync(_manager);

        var page = RenderPage<QuizPage>(p => p.Add(x => x.Id, quizId));
        page.WaitForAssertion(() => Assert.Contains("Rules for the laser cutter.", page.Find("[data-testid='quiz-description']").TextContent));
        Assert.Contains("Next attempt possible from", page.Find("[data-testid='start-problem']").TextContent);
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == $"quizzes/{quizId}/results");
        Assert.Contains(page.FindAll("a"), a => a.GetAttribute("href") == $"quizzes/{quizId}/edit");
    }
}
