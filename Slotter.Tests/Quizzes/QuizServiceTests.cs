using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Quizzes;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Quizzes;

public sealed class QuizServiceTests : BookingTestBase
{
    private static readonly ClaimsPrincipal Visitor = new(new ClaimsIdentity());

    private readonly QuizService _service;

    public QuizServiceTests()
    {
        _service = Scope.ServiceProvider.GetRequiredService<QuizService>();
        F.Time.SetLocal(At(Monday, "09:00"));
    }

    /// <summary>Assistant manages quizzes, Anna views results.</summary>
    private async Task SetUpAsync()
    {
        await InitAsync();
        var roles = F.Roles(Scope);
        var managers = (await roles.SaveAsync(Admin, null, "Quiz managers", [Permissions.ManageQuizzes])).Id!;
        Assert.True((await roles.AddMemberAsync(Admin, managers, Assistant.Id)).Succeeded);
        var viewers = (await roles.SaveAsync(Admin, null, "Quiz viewers", [Permissions.ViewQuizResults])).Id!;
        Assert.True((await roles.AddMemberAsync(Admin, viewers, Anna.Id)).Succeeded);
    }

    private static void Ok(QuizResult result) => Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => $"{e.Code} {e.Field}")));

    private async Task<int> PoolAsync(string name, int questions)
    {
        var result = await _service.SavePoolAsync(P(Assistant), 0, name);
        Ok(result);
        for (var i = 1; i <= questions; i++)
        {
            Ok(await _service.SaveQuestionAsync(P(Assistant), QuestionFor(result.Id, $"{name} question {i}")));
        }

        return result.Id;
    }

    /// <summary>Single choice with the correct option first.</summary>
    private static QuizQuestion QuestionFor(int poolId, string text) => new()
    {
        PoolId = poolId, Type = QuizQuestionType.SingleChoice, Text = text, Parts = [new("Right", true), new("Wrong")],
    };

    private async Task<int> QuizAsync(string name, int poolId, int count, Action<Quiz>? configure = null)
    {
        var quiz = new Quiz { Name = name, PassMark = 50 };
        configure?.Invoke(quiz);
        var result = await _service.SaveAsync(P(Assistant), quiz, [new QuizPoolInput(poolId, count)]);
        Ok(result);
        return result.Id;
    }

    /// <summary>Starts an attempt, answers <paramref name="right"/> questions right and the rest wrong, and submits it.</summary>
    private async Task<int> TakeAsync(ApplicationUser user, int quizId, int right)
    {
        var start = await _service.StartAsync(P(user), quizId);
        Assert.True(start.Succeeded, start.Problem?.ToString());
        var attempt = (await _service.GetAttemptAsync(P(user), start.AttemptId))!;
        for (var i = 0; i < attempt.Questions.Count; i++)
        {
            var parts = attempt.Questions[i].Parts;
            var index = parts.ToList().IndexOf(i < right ? "Right" : "Wrong");
            Assert.True(await _service.SaveAnswerAsync(P(user), start.AttemptId, i, [index]));
        }

        Assert.True(await _service.SubmitAsync(P(user), start.AttemptId));
        return start.AttemptId;
    }

    [Fact]
    public async Task Managing_needs_the_permission()
    {
        await SetUpAsync();
        Assert.Equal(QuizIssueCode.NotAllowed, Assert.Single((await _service.SavePoolAsync(P(Jdoe), 0, "Laser")).Errors).Code);
        Assert.Equal(QuizIssueCode.NotAllowed, Assert.Single((await _service.SaveQuestionAsync(P(Jdoe), QuestionFor(1, "x"))).Errors).Code);
        Assert.Equal(QuizIssueCode.NotAllowed, Assert.Single((await _service.SaveAsync(P(Jdoe), new Quiz { Name = "x" }, [])).Errors).Code);
        Assert.Equal(QuizIssueCode.NotAllowed, Assert.Single((await _service.DeletePoolAsync(P(Jdoe), 1)).Errors).Code);
        Assert.Equal(QuizIssueCode.NotAllowed, Assert.Single((await _service.DeleteQuestionAsync(P(Jdoe), 1)).Errors).Code);
        Assert.Equal(QuizIssueCode.NotAllowed, Assert.Single((await _service.DeleteAsync(P(Jdoe), 1)).Errors).Code);
        Assert.Equal(QuizIssueCode.NotAllowed, Assert.Single((await _service.DeleteAttemptAsync(P(Jdoe), 1)).Errors).Code);
        Assert.Empty(await _service.ListAsync(P(Jdoe)));
        Assert.Empty(await _service.ListPoolsAsync(P(Jdoe)));
        Assert.Null(await _service.GetPoolAsync(P(Jdoe), 1));
        Assert.Null(await _service.GetQuestionAsync(P(Jdoe), 1));
        Assert.Null(await _service.GetForEditAsync(P(Jdoe), 1));
        Assert.Null(await _service.GetNameForResultsAsync(P(Jdoe), 1));
        Assert.Empty(await _service.GetResultsAsync(P(Jdoe), 1));
        Assert.Null(await _service.GetPageAsync(Visitor, 1));
        Assert.True((await _service.StartAsync(Visitor, 1)).NotFound);
        Assert.Null(await _service.GetAttemptAsync(Visitor, 1));
        Assert.False(await _service.SaveAnswerAsync(Visitor, 1, 0, null));
        Assert.False(await _service.SubmitAsync(Visitor, 1));
    }

    [Fact]
    public async Task Pools_have_unique_names_and_cannot_be_deleted_while_used()
    {
        await SetUpAsync();
        var laser = await PoolAsync("Laser basics", 3);
        Assert.Equal(QuizIssueCode.NameTaken, Assert.Single((await _service.SavePoolAsync(P(Assistant), 0, " laser BASICS ")).Errors).Code);
        Assert.Equal(QuizIssueCode.NameRequired, Assert.Single((await _service.SavePoolAsync(P(Assistant), 0, " ")).Errors).Code);
        Assert.Equal(QuizIssueCode.NotFound, Assert.Single((await _service.SavePoolAsync(P(Assistant), 999, "Other")).Errors).Code);
        Ok(await _service.SavePoolAsync(P(Assistant), laser, "Laser basics"));
        Ok(await _service.SavePoolAsync(P(Assistant), laser, "Laser safety basics"));

        await QuizAsync("Laser safety", laser, 2);
        var pools = await _service.ListPoolsAsync(P(Assistant));
        var summary = Assert.Single(pools);
        Assert.Equal(("Laser safety basics", 3), (summary.Name, summary.Questions));
        Assert.Equal(["Laser safety"], summary.Quizzes);
        var inUse = Assert.Single((await _service.DeletePoolAsync(P(Assistant), laser)).Errors);
        Assert.Equal((QuizIssueCode.PoolInUse, "Laser safety"), (inUse.Code, inUse.Name));
        Assert.Equal(QuizIssueCode.NotFound, Assert.Single((await _service.DeletePoolAsync(P(Assistant), 999)).Errors).Code);

        var spare = await PoolAsync("Spare", 1);
        Ok(await _service.DeletePoolAsync(P(Assistant), spare));
        Assert.False(await DbAsync(db => db.QuizQuestions.AnyAsync(q => q.PoolId == spare)));
    }

    [Fact]
    public async Task Questions_are_validated_saved_and_deleted()
    {
        await SetUpAsync();
        var pool = await PoolAsync("Laser basics", 0);
        var invalid = QuestionFor(pool, " ");
        var rejected = await _service.SaveQuestionAsync(P(Assistant), invalid);
        Assert.Equal(QuizIssueCode.TextRequired, Assert.Single(rejected.Errors).Code);
        Assert.Equal(" ", invalid.Text);
        Assert.Equal(QuizIssueCode.NotFound, Assert.Single((await _service.SaveQuestionAsync(P(Assistant), QuestionFor(999, "x"))).Errors).Code);

        var created = await _service.SaveQuestionAsync(P(Assistant), QuestionFor(pool, " What protects the eyes? "));
        Ok(created);
        var question = (await _service.GetQuestionAsync(P(Assistant), created.Id))!;
        Assert.Equal("What protects the eyes?", question.Text);
        question.Type = QuizQuestionType.Dropdown;
        question.Choices = ["Allowed", "Forbidden"];
        question.Parts = [new("Plywood", Choice: 0), new("PVC", Choice: 1)];
        Ok(await _service.SaveQuestionAsync(P(Assistant), question));
        var stored = (await _service.GetPoolAsync(P(Assistant), pool))!.Questions.Single();
        Assert.Equal((QuizQuestionType.Dropdown, 2), (stored.Type, stored.Choices.Count));
        Assert.Equal(QuizIssueCode.NotFound, Assert.Single((await _service.SaveQuestionAsync(P(Assistant), new QuizQuestion
        {
            Id = 999, PoolId = pool, Type = QuizQuestionType.SingleChoice, Text = "x", Parts = [new("a", true), new("b")],
        })).Errors).Code);

        Ok(await _service.DeleteQuestionAsync(P(Assistant), created.Id));
        Assert.Equal(QuizIssueCode.NotFound, Assert.Single((await _service.DeleteQuestionAsync(P(Assistant), created.Id)).Errors).Code);
        Assert.Empty((await _service.GetPoolAsync(P(Assistant), pool))!.Questions);
    }

    [Fact]
    public async Task Quizzes_are_validated_and_listed()
    {
        await SetUpAsync();
        var laser = await PoolAsync("Laser basics", 3);
        var materials = await PoolAsync("Materials", 2);
        var tooMany = await _service.SaveAsync(P(Assistant), new Quiz { Name = "Laser safety" }, [new(laser, 4)]);
        Assert.Equal(QuizIssueCode.CountOutOfRange, Assert.Single(tooMany.Errors).Code);

        var id = await QuizAsync("Laser safety", laser, 2, q => q.ValidityMinutes = 60 * 24 * 365);
        Assert.Equal(QuizIssueCode.NameTaken,
            Assert.Single((await _service.SaveAsync(P(Assistant), new Quiz { Name = "LASER safety", PassMark = 80 }, [new(laser, 1)])).Errors).Code);
        var quiz = (await _service.GetForEditAsync(P(Assistant), id))!;
        quiz.Description = "Required for the laser cutter.";
        Ok(await _service.SaveAsync(P(Assistant), quiz, [new(materials, 1), new(laser, 3)]));
        var edited = (await _service.GetForEditAsync(P(Assistant), id))!;
        Assert.Equal([(materials, 1), (laser, 3)], edited.Pools.OrderBy(p => p.Position).Select(p => (p.PoolId, p.QuestionCount)));
        Assert.Equal(QuizIssueCode.NotFound,
            Assert.Single((await _service.SaveAsync(P(Assistant), new Quiz { Id = 999, Name = "Other", PassMark = 80 }, [new(laser, 1)])).Errors).Code);

        await TakeAsync(Jdoe, id, 4);
        var listed = Assert.Single(await _service.ListAsync(P(Anna)));
        Assert.Equal(("Laser safety", 4, 50, 1), (listed.Name, listed.Questions, listed.PassMark, listed.ValidPasses));
        Assert.Equal([new QuizOption(id, "Laser safety")], await _service.OptionsAsync());
        Assert.Equal(2, (await _service.PoolOptionsAsync(P(Assistant))).Count);
    }

    [Fact]
    public async Task Taking_a_quiz_draws_questions_saves_answers_and_scores()
    {
        await SetUpAsync();
        var laser = await PoolAsync("Laser basics", 6);
        var id = await QuizAsync("Laser safety", laser, 4, q => q.ValidityMinutes = 60);

        var page = (await _service.GetPageAsync(P(Jdoe), id))!;
        Assert.Equal((4, 50, (QuizPass?)null, (int?)null, (QuizStartProblem?)null), (page.Questions, page.PassMark, page.Pass, page.OpenAttemptId, page.StartProblem));
        Assert.False(page.CanManage || page.CanViewResults);

        var start = await _service.StartAsync(P(Jdoe), id);
        Assert.Equal(start.AttemptId, (await _service.StartAsync(P(Jdoe), id)).AttemptId);
        Assert.Equal(start.AttemptId, (await _service.GetPageAsync(P(Jdoe), id))!.OpenAttemptId);
        var attempt = (await _service.GetAttemptAsync(P(Jdoe), start.AttemptId))!;
        Assert.Equal(4, attempt.Questions.Count);
        Assert.All(attempt.Questions, q => Assert.Null(q.Solution));
        Assert.All(attempt.Questions, q => Assert.Null(q.Correct));
        Assert.Null(attempt.User);
        Assert.Null(await _service.GetAttemptAsync(P(Ben), start.AttemptId));

        Assert.False(await _service.SaveAnswerAsync(P(Jdoe), start.AttemptId, 0, [5]));
        Assert.False(await _service.SaveAnswerAsync(P(Jdoe), start.AttemptId, 9, [0]));
        Assert.False(await _service.SaveAnswerAsync(P(Ben), start.AttemptId, 0, [0]));
        var right = attempt.Questions[0].Parts.ToList().IndexOf("Right");
        Assert.True(await _service.SaveAnswerAsync(P(Jdoe), start.AttemptId, 0, [right]));
        Assert.Equal([right], (await _service.GetAttemptAsync(P(Jdoe), start.AttemptId))!.Questions[0].Answer);

        var forViewer = (await _service.GetAttemptAsync(P(Anna), start.AttemptId))!;
        Assert.Equal("jdoe", forViewer.User!.UserName);
        Assert.Equal([right], forViewer.Questions[0].Solution);

        Assert.True(await _service.SubmitAsync(P(Jdoe), start.AttemptId));
        Assert.False(await _service.SubmitAsync(P(Jdoe), start.AttemptId));
        Assert.False(await _service.SaveAnswerAsync(P(Jdoe), start.AttemptId, 1, [0]));
        var result = (await _service.GetAttemptAsync(P(Jdoe), start.AttemptId))!;
        Assert.Equal((25, false, (DateTime?)null), (result.Score, result.Passed, result.ValidUntil));
        Assert.Equal([true, false, false, false], result.Questions.Select(q => q.Correct!.Value));

        F.Time.Advance(TimeSpan.FromMinutes(10));
        var passed = await TakeAsync(Jdoe, id, 2);
        var passedView = (await _service.GetAttemptAsync(P(Jdoe), passed))!;
        Assert.Equal((50, true), (passedView.Score, passedView.Passed));
        Assert.Equal(passedView.SubmittedAt!.Value.AddMinutes(60), passedView.ValidUntil);
        page = (await _service.GetPageAsync(P(Jdoe), id))!;
        Assert.Equal(passedView.SubmittedAt, page.Pass!.SubmittedAt);
        Assert.Equal([passed, start.AttemptId], page.Attempts.Select(a => a.Id));
    }

    [Fact]
    public async Task Result_viewers_take_their_own_attempt_without_the_solution()
    {
        await SetUpAsync();
        var laser = await PoolAsync("Laser basics", 4);
        var id = await QuizAsync("Laser safety", laser, 2);

        var start = await _service.StartAsync(P(Anna), id);
        var open = (await _service.GetAttemptAsync(P(Anna), start.AttemptId))!;
        Assert.Null(open.User);
        Assert.All(open.Questions, q => Assert.Null(q.Solution));
        var right = open.Questions[0].Parts.ToList().IndexOf("Right");
        Assert.True(await _service.SaveAnswerAsync(P(Anna), start.AttemptId, 0, [right]));
        Assert.True(await _service.SubmitAsync(P(Anna), start.AttemptId));

        var submitted = (await _service.GetAttemptAsync(P(Anna), start.AttemptId))!;
        Assert.Equal(50, submitted.Score);
        Assert.Equal([right], submitted.Questions[0].Solution);
    }

    [Fact]
    public async Task Answers_saved_at_the_same_time_and_during_submit_are_kept()
    {
        await SetUpAsync();
        var laser = await PoolAsync("Laser basics", 6);
        var id = await QuizAsync("Laser safety", laser, 6);
        var start = await _service.StartAsync(P(Jdoe), id);

        Assert.All(await Task.WhenAll(Enumerable.Range(0, 6).Select(i => _service.SaveAnswerAsync(P(Jdoe), start.AttemptId, i, [0]))), Assert.True);
        Assert.All((await _service.GetAttemptAsync(P(Jdoe), start.AttemptId))!.Questions, q => Assert.Equal([0], q.Answer));

        var saves = Enumerable.Range(0, 6).Select(i => _service.SaveAnswerAsync(P(Jdoe), start.AttemptId, i, [1])).ToList();
        var submit = _service.SubmitAsync(P(Jdoe), start.AttemptId);
        await Task.WhenAll([.. saves, submit]);
        Assert.True(await submit);
        var result = (await _service.GetAttemptAsync(P(Jdoe), start.AttemptId))!;
        Assert.All(result.Questions, q => Assert.NotNull(q.Correct));
        Assert.Equal(result.Score, result.Questions.Count(q => q.Correct == true) * 100 / 6);
    }

    [Fact]
    public async Task Attempt_limit_and_wait_time_apply_until_an_attempt_is_deleted()
    {
        await SetUpAsync();
        var laser = await PoolAsync("Laser basics", 2);
        var id = await QuizAsync("Laser safety", laser, 2, q => { q.AttemptLimit = 2; q.WaitMinutes = 60; });

        var first = await TakeAsync(Jdoe, id, 0);
        var page = (await _service.GetPageAsync(P(Jdoe), id))!;
        Assert.Equal((QuizStartProblem.Wait, 1, (int?)2), (page.StartProblem!.Value, page.AttemptsUsed, page.AttemptLimit));
        Assert.Equal(F.Time.GetUtcNow().UtcDateTime.AddMinutes(60), page.NextAttemptAt);
        Assert.Equal(QuizStartProblem.Wait, (await _service.StartAsync(P(Jdoe), id)).Problem);

        F.Time.Advance(TimeSpan.FromHours(1));
        await TakeAsync(Jdoe, id, 0);
        F.Time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(QuizStartProblem.NoAttemptsLeft, (await _service.StartAsync(P(Jdoe), id)).Problem);
        Assert.Equal([2, 1], (await _service.GetPageAsync(P(Jdoe), id))!.Attempts.Select(a => a.Number));

        var rows = await _service.GetResultsAsync(P(Anna), id, Jdoe.Id, AttemptFilter.Failed);
        Assert.Equal(2, rows.Count);
        Assert.Empty(await _service.GetResultsAsync(P(Anna), id, filter: AttemptFilter.Passed));
        Assert.Empty(await _service.GetResultsAsync(P(Anna), id, filter: AttemptFilter.Open));
        Assert.Equal(2, (await _service.GetResultsAsync(P(Anna), id)).Count);
        Assert.Equal("Laser safety", await _service.GetNameForResultsAsync(P(Anna), id));
        Assert.Equal("jdoe", Assert.Single(await _service.SearchUsersAsync("jdo")).UserName);
        Assert.Empty(await _service.SearchUsersAsync("j"));

        Ok(await _service.DeleteAttemptAsync(P(Anna), first));
        Assert.Equal(QuizIssueCode.NotFound, Assert.Single((await _service.DeleteAttemptAsync(P(Anna), first)).Errors).Code);
        Assert.True((await _service.StartAsync(P(Jdoe), id)).Succeeded);
        Assert.Single(await _service.GetResultsAsync(P(Anna), id, filter: AttemptFilter.Open));

        var logged = (await F.EventsAsync()).Single(e => e.Type == EventTypes.Quizzes.AttemptDeleted);
        Assert.Equal(("Laser safety", "jdoe"), (logged.SubjectName, logged.Details[EventDetailKeys.UserName]));
    }

    [Fact]
    public async Task Changes_are_logged_and_quizzes_required_by_events_are_kept()
    {
        await SetUpAsync();
        var laser = await PoolAsync("Laser basics", 1);
        var question = (await _service.GetPoolAsync(P(Assistant), laser))!.Questions.Single();
        Ok(await _service.SaveQuestionAsync(P(Assistant), question));
        var id = await QuizAsync("Laser safety", laser, 1);
        Ok(await _service.SaveAsync(P(Assistant), (await _service.GetForEditAsync(P(Assistant), id))!, [new(laser, 1)]));

        var events = Scope.ServiceProvider.GetRequiredService<EventService>();
        var input = new EventInput("Laser cutter introduction", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"), null, null,
            Assistant.Id, [], new EventRegistrationInput(true, RequiredQuizId: id));
        var ev = await events.SaveAsync(Admin, null, null, input, null);
        Assert.True(ev.Succeeded);
        var inUse = Assert.Single((await _service.DeleteAsync(P(Assistant), id)).Errors);
        Assert.Equal((QuizIssueCode.QuizInUse, "Laser cutter introduction"), (inUse.Code, inUse.Name));

        F.Time.SetLocal(At(Monday.AddDays(2), "09:00"));
        Ok(await _service.DeleteAsync(P(Assistant), id));
        Assert.Equal(QuizIssueCode.NotFound, Assert.Single((await _service.DeleteAsync(P(Assistant), id)).Errors).Code);
        Assert.Null((await events.GetAsync(Admin, ev.Id!.Value))!.RequiredQuizId);
        Ok(await _service.DeleteQuestionAsync(P(Assistant), question.Id));
        Ok(await _service.DeletePoolAsync(P(Assistant), laser));

        var logged = (await F.EventsAsync()).Where(e => e.Category == EventCategory.Quizzes).OrderBy(e => e.Id).Select(e => e.Type);
        Assert.Equal([EventTypes.Quizzes.PoolCreated, EventTypes.Quizzes.QuestionCreated, EventTypes.Quizzes.QuestionChanged, EventTypes.Quizzes.Created,
            EventTypes.Quizzes.Changed, EventTypes.Quizzes.Deleted, EventTypes.Quizzes.QuestionDeleted, EventTypes.Quizzes.PoolDeleted], logged);
    }

    [Fact]
    public async Task Event_registration_needs_a_valid_pass()
    {
        await SetUpAsync();
        var laser = await PoolAsync("Laser basics", 2);
        var id = await QuizAsync("Laser safety", laser, 2, q => q.ValidityMinutes = 60 * 24 * 7);
        var events = Scope.ServiceProvider.GetRequiredService<EventService>();
        var registrations = Scope.ServiceProvider.GetRequiredService<EventRegistrationService>();
        var input = new EventInput("Laser cutter introduction", null, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(1), "15:00"), 1, null,
            Assistant.Id, [], new EventRegistrationInput(true, RequiredQuizId: id));
        var missing = await events.SaveAsync(Admin, null, null, input with { Registration = input.Registration with { RequiredQuizId = 999 } }, null);
        Assert.Equal(EventProblemCode.QuizNotFound, Assert.Single(missing.Problems).Code);
        var eventId = (await events.SaveAsync(Admin, null, null, input, null)).Id!.Value;
        var noAnswers = new Dictionary<string, string?>();

        var page = (await registrations.GetPageAsync(P(Jdoe), eventId))!;
        Assert.Equal(RegistrationProblemCode.QuizNotPassed, page.RegisterProblem);
        Assert.Equal((id, "Laser safety", (QuizPass?)null), (page.RequiredQuiz!.QuizId, page.RequiredQuiz.Name, page.RequiredQuiz.Pass));
        Assert.Equal(RegistrationProblemCode.QuizNotPassed, Assert.Single((await registrations.RegisterAsync(P(Jdoe), eventId, noAnswers, true)).Problems).Code);

        await TakeAsync(Jdoe, id, 2);
        Assert.True((await registrations.RegisterAsync(P(Jdoe), eventId, noAnswers, true)).Succeeded);
        Assert.NotNull((await registrations.GetPageAsync(P(Jdoe), eventId))!.RequiredQuiz!.Pass);

        page = (await registrations.GetPageAsync(P(Ben), eventId))!;
        Assert.Equal(RegistrationProblemCode.QuizNotPassed, page.JoinProblem);
        Assert.Equal(RegistrationProblemCode.QuizNotPassed, Assert.Single((await registrations.JoinWaitingListAsync(P(Ben), eventId, noAnswers, true)).Problems).Code);
    }

    [Fact]
    public async Task Event_templates_carry_the_required_quiz()
    {
        await SetUpAsync();
        var id = await QuizAsync("Laser safety", await PoolAsync("Laser basics", 1), 1);
        var templates = Scope.ServiceProvider.GetRequiredService<EventTemplateService>();
        var input = new EventTemplateInput("Laser cutter introduction", null, 120, 8, null, [], new EventRegistrationInput(true, RequiredQuizId: id));
        Assert.Equal(EventProblemCode.QuizNotFound, Assert.Single((await templates.SaveAsync(Admin, null,
            input with { Registration = new EventRegistrationInput(true, RequiredQuizId: 999) })).Problems).Code);
        var saved = await templates.SaveAsync(Admin, null, input);
        Assert.True(saved.Succeeded);
        var template = (await templates.GetAsync(Admin, saved.Id!.Value))!;
        Assert.Equal(id, template.RequiredQuizId);
        Assert.Equal(id, template.NewEvent(At(Monday.AddDays(1), "13:00"), Admin.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value).Registration!.RequiredQuizId);
        Assert.Equal(id, Assert.Single((await templates.GetAllAsync(Admin))!).RequiredQuizId);
    }

    [Fact]
    public async Task Deleting_an_account_deletes_its_attempts()
    {
        await SetUpAsync();
        var id = await QuizAsync("Laser safety", await PoolAsync("Laser basics", 1), 1);
        await TakeAsync(Jdoe, id, 1);
        await TakeAsync(Ben, id, 1);
        await using (var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            await new QuizAttemptDeletionParticipant().OnDeletingAsync(db, Jdoe, false, CancellationToken.None);
        }

        Assert.Equal(["ben"], (await _service.GetResultsAsync(P(Anna), id)).Select(r => r.User.UserName));
    }

    private async Task<T> DbAsync<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        await using var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await query(db);
    }
}
