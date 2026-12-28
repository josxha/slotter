using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Quizzes;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Quizzes through <see cref="QuizService"/>, arranged by <see cref="QuizData"/>. "An authorized user" is "quizmaster"; "assistant" holds
/// "View quiz results" unless a step arranged it. The quiz "Laser safety" draws from "Laser basics" unless a step says otherwise.
/// </summary>
[Binding]
[Scope(Feature = "quizzes")]
public sealed class QuizSteps(SlotterDriver driver, QuizData quizzes, ServiceSteps service)
{
    private const string Quiz = "Laser safety";
    private const string Material = "Which material must not be cut?";

    private QuizResult? _result;
    private QuizStartResult? _start;
    private QuizPass? _pass;
    private int? _attempt;
    private int? _question;
    private IReadOnlyList<string>? _questionsBefore;
    private List<AttemptRow>? _rows;

    private async Task<QuizResult> AsManagerAsync(Func<QuizService, System.Security.Claims.ClaimsPrincipal, Task<QuizResult>> action) =>
        _result = await quizzes.WithAsync(async s => await action(s, await quizzes.ManagerAsync()));

    private void ExpectRejected(QuizIssueCode code, string? field = null, string? name = null)
    {
        Assert.NotNull(_result);
        Assert.False(_result.Succeeded, "The operation succeeded.");
        Assert.Contains(_result.Errors, e => e.Code == code && (field is null || e.Field == field) && (name is null || e.Name == name));
    }

    private Task<System.Security.Claims.ClaimsPrincipal> AssistantAsync() => quizzes.UserAsync("assistant", Permissions.ViewQuizResults);

    private async Task<AttemptView> AttemptAsync() => await quizzes.AttemptAsync("jdoe", _attempt!.Value);

    private async Task<QuizPageInfo> PageAsync(string userName) =>
        (await quizzes.WithAsync(async s => await s.GetPageAsync(await quizzes.UserAsync(userName), quizzes.Quiz(Quiz))))!;

    // --- Permissions ---

    [When(@"^""(\w+)"" tries to change the quiz ""([^""]+)""$")]
    public async Task TriesToChange(string userName, string name)
    {
        await quizzes.QuizAsync(name);
        var edit = (await quizzes.WithAsync(async s => await s.GetForEditAsync(await quizzes.ManagerAsync(), quizzes.Quiz(name))))!;
        edit.PassMark = 50;
        _result = await quizzes.WithAsync(s => s.SaveAsync(driver.Principal(userName), edit,
            edit.Pools.Select(p => new QuizPoolInput(p.PoolId, p.QuestionCount)).ToList()));
    }

    [Then(@"^the change is rejected$")]
    public void ChangeRejected() => ExpectRejected(QuizIssueCode.NotAllowed);

    // --- Pools and questions ---

    [Given(@"^the pool ""([^""]+)""$")]
    public Task WithPool(string name) => quizzes.PoolAsync(name);

    [Given(@"^the pool ""([^""]+)"" has (\d+) questions$")]
    public Task PoolWithQuestions(string name, int count) => quizzes.PoolAsync(name, count);

    [When(@"^a pool ""([^""]+)"" is created$")]
    public Task PoolCreated(string name) => AsManagerAsync((s, user) => s.SavePoolAsync(user, 0, name));

    [Then(@"^the save is rejected with a message at the (name|text|options|number of questions)$")]
    public void SaveRejectedAt(string field)
    {
        Assert.NotNull(_result);
        Assert.False(_result.Succeeded, "The save succeeded.");
        Assert.Contains(_result.Errors, e => field switch
        {
            "name" => e.Field == QuizFields.Name,
            "text" => e.Field == QuizFields.Text,
            "options" => e.Field == QuizFields.Parts,
            _ => e.Code == QuizIssueCode.CountOutOfRange && e.Field == QuizFields.PoolCount(0),
        });
    }

    [Given(@"^the quiz ""([^""]+)"" draws from the pool ""([^""]+)""$")]
    public Task QuizDrawsFrom(string name, string pool) => quizzes.QuizAsync(name, [(pool, 2)]);

    [When(@"^an authorized user deletes ""([^""]+)""$")]
    public Task AuthorizedDeletes(string name) => quizzes.HasPool(name)
        ? AsManagerAsync((s, user) => s.DeletePoolAsync(user, quizzes.Pool(name)))
        : AsManagerAsync((s, user) => s.DeleteAsync(user, quizzes.Quiz(name)));

    [Then(@"^the deletion is rejected with ""used by ([^""]+)""$")]
    public void RejectedUsedBy(string quiz) => ExpectRejected(QuizIssueCode.PoolInUse, name: quiz);

    [Then(@"^the deletion is rejected with ""required by ([^""]+)""$")]
    public void RejectedRequiredBy(string ev) => ExpectRejected(QuizIssueCode.QuizInUse, name: ev);

    [When(@"^a question with an empty text is saved$")]
    public async Task EmptyText()
    {
        var pool = await quizzes.PoolAsync("Laser basics");
        var question = QuizData.SingleChoice(" ", "Safety glasses", "Sunglasses");
        question.PoolId = pool;
        await AsManagerAsync((s, user) => s.SaveQuestionAsync(user, question));
    }

    [When(@"^a single choice question with two correct options is saved$")]
    public async Task TwoCorrect()
    {
        var pool = await quizzes.PoolAsync("Laser basics");
        var question = QuizData.SingleChoice("Which glasses protect against the laser?", "Safety glasses", "Sunglasses");
        question.Parts = question.Parts.Select(p => p with { Correct = true }).ToList();
        question.PoolId = pool;
        await AsManagerAsync((s, user) => s.SaveQuestionAsync(user, question));
    }

    /// <summary>A quiz "Laser safety" with only <paramref name="question"/>; "jdoe" starts it.</summary>
    private async Task OnlyQuestionAsync(QuizQuestion question)
    {
        await quizzes.QuestionAsync("Single question", question);
        await quizzes.QuizAsync(Quiz, [("Single question", 1)]);
        _attempt = await quizzes.StartAsync("jdoe", Quiz);
    }

    [Given(@"^a multiple choice question with the correct options ""([^""]+)"" and ""([^""]+)""$")]
    public Task MultipleChoice(string first, string second) => OnlyQuestionAsync(new QuizQuestion
    {
        Type = QuizQuestionType.MultipleChoice, Text = "What protects against the laser?",
        Parts = [new(first, true), new(second, true), new("Sunglasses")],
    });

    [Given(@"^an ordering question with the items ""([^""]+)"", ""([^""]+)"", ""([^""]+)"" in this order$")]
    public Task Ordering(string first, string second, string third) => OnlyQuestionAsync(new QuizQuestion
    {
        Type = QuizQuestionType.Ordering, Text = "Put the steps in order", Parts = [new(first), new(second), new(third)],
    });

    [Given(@"^a dropdown question with the choices ""([^""]+)"", ""([^""]+)"" and ""([^""]+)"", item ""([^""]+)"" with correct choice ""([^""]+)"" and item ""([^""]+)"" with correct choice ""([^""]+)""$")]
    public Task Dropdown(string a, string b, string c, string firstItem, string firstChoice, string secondItem, string secondChoice)
    {
        List<string> choices = [a, b, c];
        return OnlyQuestionAsync(new QuizQuestion
        {
            Type = QuizQuestionType.Dropdown, Text = "Match the materials", Choices = choices,
            Parts = [new(firstItem, Choice: choices.IndexOf(firstChoice)), new(secondItem, Choice: choices.IndexOf(secondChoice))],
        });
    }

    [When(@"^""(\w+)"" chooses only ""([^""]+)""$")]
    public async Task ChoosesOnly(string userName, string option)
    {
        await quizzes.AnswerAsync(userName, _attempt!.Value, 0, option);
        await quizzes.SubmitAsync(userName, _attempt.Value);
    }

    private async Task<QuizQuestion> SourceQuestionAsync() =>
        (await quizzes.WithAsync(async s => await s.GetPoolAsync(await quizzes.ManagerAsync(), quizzes.Pool("Single question"))))!.Questions[0];

    [When(@"^""(\w+)"" submits the items in this order$")]
    public async Task SubmitsInOrder(string userName)
    {
        var source = await SourceQuestionAsync();
        await quizzes.AnswerAsync(userName, _attempt!.Value, 0, source.Parts.Select(p => p.Text).ToArray());
        await quizzes.SubmitAsync(userName, _attempt.Value);
    }

    [When(@"^""(\w+)"" chooses ""([^""]+)"" and ""([^""]+)""$")]
    public async Task ChoosesTwo(string userName, string first, string second)
    {
        var question = (await AttemptAsync()).Questions[0];
        // The items keep the order of the question in the step; the attempt may show them in another order.
        var source = await SourceQuestionAsync();
        var byItem = new Dictionary<string, string> { [source.Parts[0].Text] = first, [source.Parts[1].Text] = second };
        await quizzes.AnswerAsync(userName, _attempt!.Value, 0, question.Parts.Select(p => byItem[p]).ToArray());
        await quizzes.SubmitAsync(userName, _attempt.Value);
    }

    [Then(@"^the question counts as (correct|wrong)$")]
    public async Task QuestionCounts(string result) =>
        Assert.Equal(result == "correct", (await AttemptAsync()).Questions[0].Correct);

    // --- Quizzes ---

    [When(@"^a quiz is saved that draws (\d+) questions from ""([^""]+)""$")]
    public Task QuizDraws(int count, string pool) =>
        AsManagerAsync((s, user) => s.SaveAsync(user, new Quiz { Name = Quiz, PassMark = 80 }, [new QuizPoolInput(quizzes.Pool(pool), count)]));

    [When(@"^an authorized user saves the quiz ""([^""]+)"" with (\d+) questions from ""([^""]+)"", (\d+) from ""([^""]+)"" and pass mark (\d+) %$")]
    public async Task SavesWithTwoPools(string name, int first, string firstPool, int second, string secondPool, int passMark)
    {
        var a = await quizzes.PoolAsync(firstPool, first + 2);
        var b = await quizzes.PoolAsync(secondPool, second);
        await AsManagerAsync((s, user) => s.SaveAsync(user, new Quiz { Name = name, PassMark = passMark }, [new(a, first), new(b, second)]));
    }

    [Then(@"^the quiz ""([^""]+)"" has (\d+) questions and pass mark (\d+) %$")]
    public async Task QuizHas(string name, int questions, int passMark)
    {
        Assert.True(_result!.Succeeded, string.Join(", ", _result.Errors.Select(e => e.Code)));
        var summary = Assert.Single(await quizzes.WithAsync(async s => await s.ListAsync(await quizzes.ManagerAsync())), q => q.Name == name);
        Assert.Equal((questions, passMark), (summary.Questions, summary.PassMark));
    }

    // --- Attempts ---

    [Given(@"^the quiz ""([^""]+)"" allows (\d+) attempts and ""(\w+)"" failed (\d+) attempts$")]
    public async Task LimitAndFailed(string name, int limit, string userName, int failed)
    {
        await quizzes.QuizAsync(name, [("Laser basics", 2)], attemptLimit: limit);
        for (var i = 0; i < failed; i++)
        {
            _attempt = await quizzes.TakeAsync(userName, name, 0);
        }
    }

    [When(@"^""(\w+)"" tries to start the quiz$")]
    public async Task TriesToStart(string userName) =>
        _start = await quizzes.WithAsync(async s => await s.StartAsync(await quizzes.UserAsync(userName), quizzes.Quiz(Quiz)));

    [Then(@"^the start is rejected with ""no attempts left""$")]
    public void NoAttemptsLeft() => Assert.Equal(QuizStartProblem.NoAttemptsLeft, _start!.Problem);

    [Given(@"^the quiz ""([^""]+)"" has a wait time of 1 hour and ""(\w+)"" failed an attempt (\d+) minutes ago$")]
    public async Task WaitTime(string name, string userName, int minutes)
    {
        await quizzes.QuizAsync(name, [("Laser basics", 2)], waitMinutes: 60);
        await quizzes.FailAtAsync(userName, name, driver.MinutesAgo(minutes));
    }

    [Then(@"^the start is rejected with ""next attempt in (\d+) minutes""$")]
    public async Task NextAttemptIn(int minutes)
    {
        Assert.Equal(QuizStartProblem.Wait, _start!.Problem);
        var next = (await PageAsync("jdoe")).NextAttemptAt!.Value;
        Assert.Equal(TimeSpan.FromMinutes(minutes), next - driver.Server.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
    }

    [Given(@"^the quiz ""([^""]+)"" allows 1 attempt and a pass validity of (\d+) days, and ""(\w+)"" passed it (\d+) days ago$")]
    public async Task LimitOneExpired(string name, int validity, string userName, int daysAgo)
    {
        await quizzes.QuizAsync(name, [("Laser basics", 2)], attemptLimit: 1, validityMinutes: validity * 24 * 60);
        await quizzes.PassAtAsync(userName, name, driver.Day(-daysAgo, 9));
    }

    [Given(@"^the quiz ""([^""]+)"" has a pass validity of (\d+) days and ""(\w+)"" passed it (\d+) days ago$")]
    public async Task Expired(string name, int validity, string userName, int daysAgo)
    {
        await quizzes.QuizAsync(name, [("Laser basics", 2)], validityMinutes: validity * 24 * 60);
        await quizzes.PassAtAsync(userName, name, driver.Day(-daysAgo, 9));
    }

    [When(@"^""(\w+)"" starts the quiz$")]
    public Task Starts(string userName) => TriesToStart(userName);

    [Then(@"^a new attempt is started$")]
    public async Task NewAttempt()
    {
        Assert.True(_start!.Succeeded, _start.Problem?.ToString());
        Assert.Null((await quizzes.AttemptAsync("jdoe", _start.AttemptId)).SubmittedAt);
    }

    [Given(@"^the quiz ""([^""]+)"" draws (\d+) questions from ""([^""]+)"" and (\d+) from ""([^""]+)""$")]
    public async Task DrawsFromTwo(string name, int first, string firstPool, int second, string secondPool)
    {
        await quizzes.PoolAsync(firstPool, first + 3);
        await quizzes.PoolAsync(secondPool, second + 3);
        await quizzes.QuizAsync(name, [(firstPool, first), (secondPool, second)]);
    }

    [Then(@"^the attempt has (\d+) questions from ""([^""]+)"" and (\d+) from ""([^""]+)""$")]
    public async Task AttemptHas(int first, string firstPool, int second, string secondPool)
    {
        var texts = (await quizzes.AttemptAsync("jdoe", _start!.AttemptId)).Questions.Select(q => q.Text).ToList();
        Assert.Equal(first + second, texts.Count);
        Assert.Equal(first, texts.Count(t => t.StartsWith($"{firstPool} question ", StringComparison.Ordinal)));
        Assert.Equal(second, texts.Count(t => t.StartsWith($"{secondPool} question ", StringComparison.Ordinal)));
        Assert.Equal(texts.Count, texts.Distinct().Count());
    }

    [Given(@"^""(\w+)"" started the quiz ""([^""]+)"" and left the page$")]
    public async Task StartedAndLeft(string userName, string name)
    {
        await quizzes.QuizAsync(name, [("Laser basics", 3)]);
        await quizzes.PoolAsync("Laser basics", 5);
        _attempt = await quizzes.StartAsync(userName, name);
        _questionsBefore = (await AttemptAsync()).Questions.Select(q => q.Text).ToList();
    }

    [When(@"^""(\w+)"" starts the quiz again$")]
    public Task StartsAgain(string userName) => TriesToStart(userName);

    [Then(@"^the attempt shows the same questions as before$")]
    public async Task SameQuestions()
    {
        Assert.Equal(_attempt, _start!.AttemptId);
        Assert.Equal(_questionsBefore, (await AttemptAsync()).Questions.Select(q => q.Text));
    }

    [Given(@"^""(\w+)"" passed an attempt with the question ""([^""]+)""$")]
    public async Task PassedWithQuestion(string userName, string text)
    {
        _question = await quizzes.QuestionAsync("Materials", QuizData.SingleChoice(text, "PVC", "Plywood", "Acrylic"));
        await quizzes.QuizAsync(Quiz, [("Materials", 1)]);
        _attempt = await quizzes.StartAsync(userName, Quiz);
        await quizzes.AnswerAsync(userName, _attempt.Value, 0, "PVC");
        await quizzes.SubmitAsync(userName, _attempt.Value);
    }

    [When(@"^an authorized user changes the correct option of this question$")]
    public async Task ChangesCorrectOption()
    {
        var question = (await quizzes.WithAsync(async s => await s.GetQuestionAsync(await quizzes.ManagerAsync(), _question!.Value)))!;
        question.Parts = question.Parts.Select(p => p with { Correct = p.Text == "Plywood" }).ToList();
        await AsManagerAsync((s, user) => s.SaveQuestionAsync(user, question));
        Assert.True(_result!.Succeeded);
    }

    [Then(@"^the attempt of ""(\w+)"" still counts as passed$")]
    public async Task StillPassed(string userName)
    {
        Assert.True((await quizzes.AttemptAsync(userName, _attempt!.Value)).Passed);
        Assert.NotNull((await PageAsync(userName)).Pass);
    }

    // --- Scoring ---

    [Given(@"^an attempt of a quiz with pass mark (\d+) % has (\d+) questions$")]
    public async Task AttemptWithPassMark(int passMark, int questions)
    {
        await quizzes.QuizAsync(Quiz, [("Laser basics", questions)], passMark: passMark);
        _attempt = await quizzes.StartAsync("jdoe", Quiz);
    }

    [Given(@"^an attempt with (\d+) questions$")]
    public Task AttemptWith(int questions) => AttemptWithPassMark(80, questions);

    private async Task AnswerAndSubmitAsync(string userName, int right, int wrong)
    {
        var count = (await AttemptAsync()).Questions.Count;
        for (var i = 0; i < count && i < right + wrong; i++)
        {
            await quizzes.AnswerAsync(userName, _attempt!.Value, i, i < right ? QuizData.Right : QuizData.Wrong);
        }

        await quizzes.SubmitAsync(userName, _attempt!.Value);
    }

    [When(@"^""(\w+)"" submits it with (\d+) correct answers$")]
    public Task SubmitsWithCorrect(string userName, int right) => AnswerAndSubmitAsync(userName, right, int.MaxValue / 2);

    [When(@"^""(\w+)"" submits it with (\d+) correct answers and one question unanswered$")]
    public async Task SubmitsWithUnanswered(string userName, int right) => await AnswerAndSubmitAsync(userName, right, 0);

    [Then(@"^the attempt has score (\d+) %$")]
    public async Task HasScore(int score) => Assert.Equal(score, (await AttemptAsync()).Score);

    [Then(@"^the attempt has score (\d+) % and is passed$")]
    public async Task HasScoreAndPassed(int score)
    {
        var attempt = await AttemptAsync();
        Assert.Equal((score, true), (attempt.Score, attempt.Passed));
    }

    [When(@"^""(\w+)"" submits an attempt with a wrong answer to ""([^""]+)""$")]
    public async Task SubmitsWrong(string userName, string text)
    {
        await quizzes.QuestionAsync("Materials", QuizData.SingleChoice(text, "PVC", "Plywood", "Acrylic"));
        await quizzes.QuizAsync(Quiz, [("Materials", 1)]);
        _attempt = await quizzes.StartAsync(userName, Quiz);
        await quizzes.AnswerAsync(userName, _attempt.Value, 0, "Plywood");
        await quizzes.SubmitAsync(userName, _attempt.Value);
    }

    [Then(@"^the result shows this question as wrong with the answer of ""(\w+)"" and without the correct option$")]
    public async Task WrongWithoutSolution(string userName)
    {
        var question = Assert.Single((await quizzes.AttemptAsync(userName, _attempt!.Value)).Questions);
        Assert.False(question.Correct);
        Assert.Equal("Plywood", question.Parts[Assert.Single(question.Answer!)]);
        Assert.Null(question.Solution);
    }

    [When(@"^the system checks whether ""(\w+)"" holds a valid pass of ""([^""]+)""$")]
    public async Task ChecksPass(string userName, string name) =>
        _pass = (await quizzes.WithAsync(async s => await s.GetPageAsync(await quizzes.UserAsync(userName), quizzes.Quiz(name))))!.Pass;

    [Then(@"^""(\w+)"" holds no valid pass$")]
    public void NoValidPass(string userName) => Assert.Null(_pass);

    // --- Results ---

    [Given(@"^""(\w+)"" failed one attempt and passed one attempt of ""([^""]+)""$")]
    public async Task FailedAndPassed(string userName, string name)
    {
        await quizzes.QuizAsync(name);
        await quizzes.FailAtAsync(userName, name, driver.MinutesAgo(30));
        await quizzes.TakeAsync(userName, name, 2);
    }

    [When(@"^a user who holds ""View quiz results"" views the attempts of ""([^""]+)""$")]
    public async Task ViewsAttempts(string name) =>
        _rows = await quizzes.WithAsync(async s => await s.GetResultsAsync(await AssistantAsync(), quizzes.Quiz(name)));

    [Then(@"^both attempts of ""(\w+)"" are listed with score and result$")]
    public void BothListed(string userName)
    {
        var rows = _rows!.Where(r => r.User.UserName == userName).ToList();
        Assert.Equal([(100, true), (0, false)], rows.Select(r => (r.Score!.Value, r.Passed)));
    }

    [When(@"^""(\w+)"" deletes the last attempt of ""(\w+)""$")]
    public async Task DeletesLast(string actor, string userName)
    {
        var principal = actor == "assistant" ? await AssistantAsync() : driver.Principal(actor);
        _result = await quizzes.WithAsync(s => s.DeleteAttemptAsync(principal, _attempt!.Value));
        Assert.True(_result.Succeeded);
    }

    [Then(@"^""(\w+)"" can start the quiz$")]
    public async Task CanStart(string userName)
    {
        Assert.Null((await PageAsync(userName)).StartProblem);
        await TriesToStart(userName);
        Assert.True(_start!.Succeeded);
    }

    [Given(@"^the upcoming event ""([^""]+)"" requires the quiz ""([^""]+)""$")]
    public async Task UpcomingEvent(string ev, string name)
    {
        var quiz = await quizzes.QuizAsync(name);
        await driver.CreateEventAsync(new EventInput(ev, null, driver.Day(1, 13), driver.Day(1, 15), 8, null, await driver.AdminIdAsync(), [],
            new EventRegistrationInput(true, RequiredQuizId: quiz)));
    }

    [Given(@"^""(\w+)"" has two attempts of ""([^""]+)""$")]
    public async Task TwoAttempts(string userName, string name)
    {
        await quizzes.QuizAsync(name);
        await quizzes.TakeAsync(userName, name, 0);
        await quizzes.TakeAsync(userName, name, 2);
    }

    [When(@"^the account ""(\w+)"" is deleted$")]
    public async Task AccountDeleted(string userName)
    {
        var admin = await driver.AdministratorAsync();
        Assert.True((await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, false))).Succeeded);
    }

    [Then(@"^""([^""]+)"" has no attempts$")]
    public async Task NoAttempts(string name) =>
        Assert.Empty(await quizzes.WithAsync(async s => await s.GetResultsAsync(await quizzes.ManagerAsync(), quizzes.Quiz(name))));

    [When(@"^""(\w+)"" deletes an attempt of ""(\w+)"" for ""([^""]+)""$")]
    public async Task DeletesAttempt(string actor, string userName, string name)
    {
        await quizzes.QuizAsync(name);
        _attempt = await quizzes.TakeAsync(userName, name, 0);
        await DeletesLast(actor, userName);
    }

    [Then(@"^the event log shows that ""(\w+)"" deleted an attempt of ""(\w+)"" for ""([^""]+)""$")]
    public async Task AttemptDeletedLogged(string actor, string userName, string name)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.Quizzes.AttemptDeleted);
        Assert.Equal((EventCategory.Quizzes, actor, name, userName), (entry.Category, entry.ActorName, entry.SubjectName, entry.Details[EventDetailKeys.UserName]));
        Assert.Contains(await service.EventLogAsync(), e => e.Contains($"{actor} deleted an attempt of {userName} at quiz {name}"));
    }
}
