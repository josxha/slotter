using System.Security.Claims;
using Slotter.Authorization;
using Slotter.Quizzes;

namespace Slotter.AcceptanceTests.Support;

/// <summary>
/// Pools, questions, quizzes and attempts arranged through <see cref="QuizService"/> by "quizmaster" (holds "Manage quizzes" and
/// "View quiz results"). Pools a step names without questions get single choice questions "&lt;pool&gt; question &lt;n&gt;" with the options
/// "Right" (correct) and "Wrong". Pools and quizzes are found by name.
/// </summary>
public sealed class QuizData(SlotterDriver driver)
{
    public const string Manager = "quizmaster";
    public const string Right = "Right";
    public const string Wrong = "Wrong";

    private readonly Dictionary<string, int> _pools = [];
    private readonly Dictionary<string, int> _quizzes = [];
    private readonly Dictionary<string, int> _questions = [];

    public Task<TResult> WithAsync<TResult>(Func<QuizService, Task<TResult>> action) => driver.WithAsync(action);

    public async Task<ClaimsPrincipal> ManagerAsync()
    {
        if (!driver.HasUser(Manager))
        {
            await driver.CreateUserAsync(Manager, [Permissions.ManageQuizzes, Permissions.ViewQuizResults], act: false);
        }

        return driver.Principal(Manager);
    }

    /// <summary><paramref name="userName"/> as principal, created with <paramref name="permissions"/> unless a step created it.</summary>
    public async Task<ClaimsPrincipal> UserAsync(string userName, params string[] permissions)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, permissions, act: false);
        }

        return driver.Principal(userName);
    }

    public bool HasPool(string name) => _pools.ContainsKey(name);

    public bool HasQuiz(string name) => _quizzes.ContainsKey(name);

    public int Pool(string name) => _pools[name];

    public int Quiz(string name) => _quizzes[name];

    public int Question(string text) => _questions[text];

    public static QuizQuestion SingleChoice(string text, string correct, params string[] others) => new()
    {
        Type = QuizQuestionType.SingleChoice, Text = text,
        Parts = [new(correct, true), .. others.Select(o => new QuizQuestionPart(o))],
    };

    /// <summary>Creates pool <paramref name="name"/> with <paramref name="questions"/> generated questions, or adds them to it.</summary>
    public async Task<int> PoolAsync(string name, int questions = 0)
    {
        if (!_pools.TryGetValue(name, out var id))
        {
            var result = await WithAsync(async s => await s.SavePoolAsync(await ManagerAsync(), 0, name));
            Check(result, $"pool {name}");
            _pools[name] = id = result.Id;
        }

        for (var i = 1; i <= questions; i++)
        {
            await QuestionAsync(name, SingleChoice($"{name} question {i}", Right, Wrong));
        }

        return id;
    }

    public async Task<int> QuestionAsync(string pool, QuizQuestion question)
    {
        question.PoolId = await PoolAsync(pool);
        var result = await WithAsync(async s => await s.SaveQuestionAsync(await ManagerAsync(), question));
        Check(result, $"question {question.Text}");
        _questions[question.Text] = result.Id;
        return result.Id;
    }

    /// <summary>Creates quiz <paramref name="name"/> drawing from the given pools, which are created with enough questions.</summary>
    public async Task<int> QuizAsync(string name, IReadOnlyList<(string Pool, int Count)> pools, int passMark = 80, int? attemptLimit = null,
        int? waitMinutes = null, int? validityMinutes = null)
    {
        var inputs = new List<QuizPoolInput>();
        foreach (var (pool, count) in pools)
        {
            var id = HasPool(pool) ? Pool(pool) : await PoolAsync(pool, count);
            inputs.Add(new QuizPoolInput(id, count));
        }

        var quiz = new Quiz { Name = name, PassMark = passMark, AttemptLimit = attemptLimit, WaitMinutes = waitMinutes, ValidityMinutes = validityMinutes };
        var result = await WithAsync(async s => await s.SaveAsync(await ManagerAsync(), quiz, inputs));
        Check(result, $"quiz {name}");
        _quizzes[name] = result.Id;
        return result.Id;
    }

    /// <summary>The quiz <paramref name="name"/> with one pool "Laser basics" of 2 questions, unless a step created it.</summary>
    public async Task<int> QuizAsync(string name) => HasQuiz(name) ? Quiz(name) : await QuizAsync(name, [("Laser basics", 2)]);

    public async Task<int> StartAsync(string userName, string quiz)
    {
        var user = await UserAsync(userName);
        var start = await WithAsync(s => s.StartAsync(user, Quiz(quiz)));
        Assert.True(start.Succeeded, $"start {quiz}: {start.Problem}");
        return start.AttemptId;
    }

    public async Task<AttemptView> AttemptAsync(string userName, int attemptId) =>
        (await WithAsync(async s => await s.GetAttemptAsync(await UserAsync(userName), attemptId)))!;

    /// <summary>Answers question <paramref name="index"/> of the attempt with the options or items of the given texts.</summary>
    public async Task AnswerAsync(string userName, int attemptId, int index, params string[] texts)
    {
        var question = (await AttemptAsync(userName, attemptId)).Questions[index];
        var answer = question.Type == QuizQuestionType.Dropdown
            ? texts.Select(t => question.Choices.ToList().IndexOf(t)).ToList()
            : texts.Select(t => question.Parts.ToList().IndexOf(t)).ToList();
        Assert.DoesNotContain(-1, answer);
        Assert.True(await WithAsync(async s => await s.SaveAnswerAsync(await UserAsync(userName), attemptId, index, answer)));
    }

    public async Task SubmitAsync(string userName, int attemptId) =>
        Assert.True(await WithAsync(async s => await s.SubmitAsync(await UserAsync(userName), attemptId)));

    /// <summary>
    /// Takes the generated questions of <paramref name="quiz"/>: answers the first <paramref name="right"/> right, the next
    /// <paramref name="wrong"/> wrong (all others if null), leaves the rest unanswered and submits.
    /// </summary>
    public async Task<int> TakeAsync(string userName, string quiz, int right, int? wrong = null)
    {
        var attemptId = await StartAsync(userName, quiz);
        var count = (await AttemptAsync(userName, attemptId)).Questions.Count;
        for (var i = 0; i < count && i < right + (wrong ?? count); i++)
        {
            await AnswerAsync(userName, attemptId, i, i < right ? Right : Wrong);
        }

        await SubmitAsync(userName, attemptId);
        return attemptId;
    }

    /// <summary>A failed attempt of <paramref name="userName"/> submitted at <paramref name="local"/>.</summary>
    public Task FailAtAsync(string userName, string quiz, DateTime local) =>
        driver.Server.AtAsync(local, () => TakeAsync(userName, quiz, 0));

    /// <summary>A passed attempt of <paramref name="userName"/> submitted at <paramref name="local"/>.</summary>
    public Task PassAtAsync(string userName, string quiz, DateTime local) =>
        driver.Server.AtAsync(local, async () => await TakeAsync(userName, quiz, int.MaxValue / 2));

    private static void Check(QuizResult result, string what) =>
        Assert.True(result.Succeeded, $"{what}: {string.Join(", ", result.Errors.Select(e => $"{e.Code} {e.Field}"))}");
}
