using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;

namespace Slotter.Quizzes;

public sealed record QuizResult(IReadOnlyList<QuizIssue> Errors, int Id = 0)
{
    public bool Succeeded => Errors.Count == 0;

    public static QuizResult Fail(QuizIssueCode code, string field = QuizFields.General, string? name = null) => new([new(code, field, name)]);
}

/// <summary>A pool in the pool list.</summary>
/// <param name="Quizzes">Names of the quizzes that draw from it, sorted.</param>
public sealed record PoolSummary(int Id, string Name, int Questions, IReadOnlyList<string> Quizzes);

/// <summary>A quiz in the quiz list.</summary>
/// <param name="ValidPasses">Users who hold a valid pass now.</param>
public sealed record QuizSummary(int Id, string Name, int Questions, int PassMark, int ValidPasses);

/// <summary>A quiz as offered in the event form.</summary>
public sealed record QuizOption(int Id, string Name);

/// <summary>A submitted attempt of the current user; <paramref name="Number"/> counts from 1 after each pass.</summary>
public sealed record OwnAttempt(int Id, int Number, DateTime SubmittedAt, int Score, bool Passed);

/// <summary>What the quiz page shows to the current user. Times are UTC.</summary>
/// <param name="Questions">Number of questions an attempt draws.</param>
/// <param name="Pass">The user's valid pass; null if none.</param>
/// <param name="AttemptsUsed">Attempts since the last pass, open attempt included.</param>
/// <param name="AttemptLimit">Null if the quiz has no attempt limit.</param>
/// <param name="NextAttemptAt">End of the wait time after a failed attempt; null if there is none.</param>
/// <param name="StartProblem">Null if the user may start or continue an attempt.</param>
/// <param name="OpenAttemptId">The attempt to continue; null if none is open.</param>
public sealed record QuizPageInfo(
    int Id,
    string Name,
    string? Description,
    int Questions,
    int PassMark,
    QuizPass? Pass,
    int AttemptsUsed,
    int? AttemptLimit,
    DateTime? NextAttemptAt,
    QuizStartProblem? StartProblem,
    int? OpenAttemptId,
    IReadOnlyList<OwnAttempt> Attempts,
    bool CanManage,
    bool CanViewResults);

/// <summary>A question of an attempt as shown. <see cref="Correct"/> is null while the attempt is open.</summary>
/// <param name="Parts">Texts of the options or items in the order shown.</param>
/// <param name="Answer">The answer given; see <see cref="AttemptQuestion.Answer"/>.</param>
/// <param name="Solution">Only for holders of "View quiz results": the correct options (indexes into <see cref="Parts"/>), the parts in
/// their correct order, or the correct choice per item; otherwise null.</param>
public sealed record AttemptQuestionView(
    QuizQuestionType Type,
    string Text,
    IReadOnlyList<string> Parts,
    IReadOnlyList<string> Choices,
    IReadOnlyList<int>? Answer,
    bool? Correct,
    IReadOnlyList<int>? Solution);

/// <summary>An attempt as the taker or a holder of "View quiz results" sees it. Times are UTC.</summary>
/// <param name="User">Only for the results; null for the taker's own view.</param>
/// <param name="ValidUntil">For a passed attempt of the taker: end of the pass validity; null if it never expires.</param>
public sealed record AttemptView(
    int Id,
    int QuizId,
    string QuizName,
    BookingPerson? User,
    DateTime StartedAt,
    DateTime? SubmittedAt,
    int? Score,
    int PassMark,
    bool Passed,
    DateTime? ValidUntil,
    IReadOnlyList<AttemptQuestionView> Questions);

public enum AttemptFilter
{
    All,
    Passed,
    Failed,
    Open,
}

/// <summary>An attempt in the results. Times are UTC.</summary>
public sealed record AttemptRow(int Id, BookingPerson User, DateTime StartedAt, DateTime? SubmittedAt, int? Score, bool Passed);

/// <summary>Result of starting an attempt: its id, or why it cannot start (<see cref="Problem"/>) or the quiz was not found.</summary>
public sealed record QuizStartResult(int AttemptId, QuizStartProblem? Problem = null, bool NotFound = false)
{
    public bool Succeeded => AttemptId > 0;
}

/// <summary>The required quiz of an event and the current user's pass, for the event page.</summary>
public sealed record QuizRequirement(int QuizId, string Name, QuizPass? Pass);

/// <summary>
/// Question pools, questions and quizzes (permission <see cref="Permissions.ManageQuizzes"/>), attempts of signed-in users, and the results
/// of all users (<see cref="Permissions.ViewQuizResults"/>). Rules: <see cref="QuizRules"/>, <see cref="QuizAttemptRules"/>.
/// </summary>
public sealed class QuizService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IEventRecorder events)
{
    public Task<bool> MayManageAsync(ClaimsPrincipal viewer, CancellationToken ct = default) => HasAsync(viewer, Permissions.ManageQuizzes, ct);

    public Task<bool> MayViewResultsAsync(ClaimsPrincipal viewer, CancellationToken ct = default) => HasAsync(viewer, Permissions.ViewQuizResults, ct);

    // ---- Pools and questions ----

    /// <summary>All pools sorted by name; empty without "Manage quizzes".</summary>
    public async Task<List<PoolSummary>> ListPoolsAsync(ClaimsPrincipal viewer, CancellationToken ct = default)
    {
        if (!await MayManageAsync(viewer, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var pools = await db.QuestionPools.AsNoTracking()
            .Select(p => new { p.Id, p.Name, Questions = p.Questions.Count })
            .ToListAsync(ct);
        var usage = await db.QuizPools.AsNoTracking().Join(db.Quizzes, p => p.QuizId, q => q.Id, (p, q) => new { p.PoolId, q.Name }).ToListAsync(ct);
        return pools.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => new PoolSummary(p.Id, p.Name, p.Questions,
                usage.Where(u => u.PoolId == p.Id).Select(u => u.Name).Order(StringComparer.CurrentCultureIgnoreCase).ToList()))
            .ToList();
    }

    /// <summary>The pool with its questions sorted by text; null if unknown or without "Manage quizzes".</summary>
    public async Task<QuestionPool?> GetPoolAsync(ClaimsPrincipal viewer, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(viewer, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var pool = await db.QuestionPools.AsNoTracking().Include(p => p.Questions).FirstOrDefaultAsync(p => p.Id == id, ct);
        pool?.Questions.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Text, b.Text));
        return pool;
    }

    /// <summary>Creates (<paramref name="id"/> 0) or renames a pool.</summary>
    public async Task<QuizResult> SavePoolAsync(ClaimsPrincipal actor, int id, string name, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return QuizResult.Fail(QuizIssueCode.NotAllowed);
        }

        var issues = QuizRules.ValidateName(ref name, QuestionPool.NameMaxLength);
        if (issues.Count > 0)
        {
            return new QuizResult(issues);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lower = name.ToLower(CultureInfo.InvariantCulture);
        if (await db.QuestionPools.AnyAsync(p => p.Id != id && p.Name.ToLower() == lower, ct))
        {
            return QuizResult.Fail(QuizIssueCode.NameTaken, QuizFields.Name);
        }

        QuestionPool? pool;
        if (id == 0)
        {
            pool = new QuestionPool();
            db.QuestionPools.Add(pool);
        }
        else if ((pool = await db.QuestionPools.FirstOrDefaultAsync(p => p.Id == id, ct)) is null)
        {
            return QuizResult.Fail(QuizIssueCode.NotFound);
        }
        else if (pool.Name == name)
        {
            return new QuizResult([], id);
        }

        pool.Name = name;
        pool.ChangedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, id == 0 ? EventTypes.Quizzes.PoolCreated : EventTypes.Quizzes.PoolChanged, SubjectTypes.QuestionPool, pool.Id, pool.Name);
        return new QuizResult([], pool.Id);
    }

    /// <summary>Deletes a pool with its questions; rejected while a quiz draws from it.</summary>
    public async Task<QuizResult> DeletePoolAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return QuizResult.Fail(QuizIssueCode.NotAllowed);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.QuestionPools.FirstOrDefaultAsync(p => p.Id == id, ct) is not { } pool)
        {
            return QuizResult.Fail(QuizIssueCode.NotFound);
        }

        var quiz = await db.QuizPools.Where(p => p.PoolId == id).Join(db.Quizzes, p => p.QuizId, q => q.Id, (p, q) => q.Name)
            .OrderBy(n => n).FirstOrDefaultAsync(ct);
        if (quiz is not null)
        {
            return QuizResult.Fail(QuizIssueCode.PoolInUse, QuizFields.General, quiz);
        }

        db.QuestionPools.Remove(pool);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Quizzes.PoolDeleted, SubjectTypes.QuestionPool, id, pool.Name);
        return new QuizResult([], id);
    }

    /// <summary>The question for the question form; null if unknown or without "Manage quizzes".</summary>
    public async Task<QuizQuestion?> GetQuestionAsync(ClaimsPrincipal viewer, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(viewer, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.QuizQuestions.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id, ct);
    }

    /// <summary>Creates (<see cref="QuizQuestion.Id"/> 0) or changes a question of pool <see cref="QuizQuestion.PoolId"/>.</summary>
    public async Task<QuizResult> SaveQuestionAsync(ClaimsPrincipal actor, QuizQuestion input, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return QuizResult.Fail(QuizIssueCode.NotAllowed);
        }

        // A copy: the form keeps what the user entered if the save is rejected.
        var question = new QuizQuestion
        {
            Id = input.Id, PoolId = input.PoolId, Type = input.Type, Text = input.Text, Parts = input.Parts.ToList(), Choices = input.Choices.ToList(),
        };
        var issues = QuizRules.NormalizeAndValidate(question);
        if (issues.Count > 0)
        {
            return new QuizResult(issues);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        QuizQuestion? entity;
        if (question.Id == 0)
        {
            if (!await db.QuestionPools.AnyAsync(p => p.Id == question.PoolId, ct))
            {
                return QuizResult.Fail(QuizIssueCode.NotFound);
            }

            entity = new QuizQuestion { PoolId = question.PoolId };
            db.QuizQuestions.Add(entity);
        }
        else if ((entity = await db.QuizQuestions.FirstOrDefaultAsync(q => q.Id == question.Id, ct)) is null)
        {
            return QuizResult.Fail(QuizIssueCode.NotFound);
        }

        entity.Type = question.Type;
        entity.Text = question.Text;
        entity.Parts = question.Parts;
        entity.Choices = question.Choices;
        entity.ChangedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, question.Id == 0 ? EventTypes.Quizzes.QuestionCreated : EventTypes.Quizzes.QuestionChanged,
            SubjectTypes.QuizQuestion, entity.Id, SubjectName(entity.Text));
        return new QuizResult([], entity.Id);
    }

    /// <summary>Deletes a question; attempts keep their copy.</summary>
    public async Task<QuizResult> DeleteQuestionAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return QuizResult.Fail(QuizIssueCode.NotAllowed);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.QuizQuestions.FirstOrDefaultAsync(q => q.Id == id, ct) is not { } question)
        {
            return QuizResult.Fail(QuizIssueCode.NotFound);
        }

        db.QuizQuestions.Remove(question);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Quizzes.QuestionDeleted, SubjectTypes.QuizQuestion, id, SubjectName(question.Text));
        return new QuizResult([], id);
    }

    // ---- Quizzes ----

    /// <summary>All quizzes sorted by name; empty without "Manage quizzes" or "View quiz results".</summary>
    public async Task<List<QuizSummary>> ListAsync(ClaimsPrincipal viewer, CancellationToken ct = default)
    {
        if (!await MayManageAsync(viewer, ct) && !await MayViewResultsAsync(viewer, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var quizzes = await db.Quizzes.AsNoTracking()
            .Select(q => new { q.Id, q.Name, q.PassMark, q.ValidityMinutes, Questions = q.Pools.Sum(p => p.QuestionCount) })
            .ToListAsync(ct);
        var passes = await db.QuizAttempts.AsNoTracking().Where(a => a.Passed && a.SubmittedAt != null)
            .GroupBy(a => new { a.QuizId, a.UserId }).Select(g => new { g.Key.QuizId, Last = g.Max(a => a.SubmittedAt!.Value) })
            .ToListAsync(ct);
        var now = clock.UtcNow;
        return quizzes.OrderBy(q => q.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(q => new QuizSummary(q.Id, q.Name, q.Questions, q.PassMark,
                passes.Count(p => p.QuizId == q.Id && (q.ValidityMinutes is not { } v || p.Last.AddMinutes(v) > now))))
            .ToList();
    }

    /// <summary>All quizzes by name, for the required quiz field of the event and template forms (their pages check the permission).</summary>
    public async Task<List<QuizOption>> OptionsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var list = await db.Quizzes.AsNoTracking().Select(q => new QuizOption(q.Id, q.Name)).ToListAsync(ct);
        return list.OrderBy(q => q.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>The quiz with its pools in order for the edit form; null if unknown or without "Manage quizzes".</summary>
    public async Task<Quiz?> GetForEditAsync(ClaimsPrincipal viewer, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(viewer, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Quizzes.AsNoTracking().Include(q => q.Pools.OrderBy(p => p.Position)).FirstOrDefaultAsync(q => q.Id == id, ct);
    }

    /// <summary>Pools with their number of questions, for the pool rows of the quiz form.</summary>
    public async Task<List<PoolSummary>> PoolOptionsAsync(ClaimsPrincipal viewer, CancellationToken ct = default) => await ListPoolsAsync(viewer, ct);

    /// <summary>Creates (<see cref="Quiz.Id"/> 0) or changes a quiz with <paramref name="pools"/> in order.</summary>
    public async Task<QuizResult> SaveAsync(ClaimsPrincipal actor, Quiz input, IReadOnlyList<QuizPoolInput> pools, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return QuizResult.Fail(QuizIssueCode.NotAllowed);
        }

        var quiz = new Quiz
        {
            Id = input.Id, Name = input.Name, Description = input.Description, PassMark = input.PassMark, AttemptLimit = input.AttemptLimit,
            WaitMinutes = input.WaitMinutes, ValidityMinutes = input.ValidityMinutes,
        };
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var poolIds = pools.Select(p => p.PoolId).Distinct().ToList();
        var sizes = await db.QuestionPools.Where(p => poolIds.Contains(p.Id))
            .Select(p => new { p.Id, Count = p.Questions.Count }).ToDictionaryAsync(p => p.Id, p => p.Count, ct);
        var issues = QuizRules.NormalizeAndValidate(quiz, pools, sizes);
        var lower = quiz.Name.ToLower(CultureInfo.InvariantCulture);
        if (quiz.Name.Length > 0 && await db.Quizzes.AnyAsync(q => q.Id != quiz.Id && q.Name.ToLower() == lower, ct))
        {
            issues.Add(new(QuizIssueCode.NameTaken, QuizFields.Name));
        }

        if (issues.Count > 0)
        {
            return new QuizResult(issues);
        }

        Quiz? entity;
        if (quiz.Id == 0)
        {
            entity = new Quiz();
            db.Quizzes.Add(entity);
        }
        else if ((entity = await db.Quizzes.Include(q => q.Pools).FirstOrDefaultAsync(q => q.Id == quiz.Id, ct)) is null)
        {
            return QuizResult.Fail(QuizIssueCode.NotFound);
        }

        entity.Name = quiz.Name;
        entity.Description = quiz.Description;
        entity.PassMark = quiz.PassMark;
        entity.AttemptLimit = quiz.AttemptLimit;
        entity.WaitMinutes = quiz.WaitMinutes;
        entity.ValidityMinutes = quiz.ValidityMinutes;
        entity.ChangedAt = clock.UtcNow;
        db.QuizPools.RemoveRange(entity.Pools);
        entity.Pools.Clear();
        await db.SaveChangesAsync(ct);
        entity.Pools.AddRange(pools.Select((p, i) => new QuizPool { PoolId = p.PoolId, Position = i, QuestionCount = p.QuestionCount }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, quiz.Id == 0 ? EventTypes.Quizzes.Created : EventTypes.Quizzes.Changed, SubjectTypes.Quiz, entity.Id, entity.Name);
        return new QuizResult([], entity.Id);
    }

    /// <summary>
    /// Deletes a quiz with its attempts; rejected while a scheduled event that has not ended requires it. Ended events and templates lose the
    /// requirement.
    /// </summary>
    public async Task<QuizResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return QuizResult.Fail(QuizIssueCode.NotAllowed);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.Quizzes.FirstOrDefaultAsync(q => q.Id == id, ct) is not { } quiz)
        {
            return QuizResult.Fail(QuizIssueCode.NotFound);
        }

        var now = clock.Now;
        var ev = await db.Events.Where(e => e.RequiredQuizId == id && e.Status == EventStatus.Scheduled && e.End > now)
            .OrderBy(e => e.Start).Select(e => e.Name).FirstOrDefaultAsync(ct);
        if (ev is not null)
        {
            return QuizResult.Fail(QuizIssueCode.QuizInUse, QuizFields.General, ev);
        }

        db.Quizzes.Remove(quiz);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Quizzes.Deleted, SubjectTypes.Quiz, id, quiz.Name);
        return new QuizResult([], id);
    }

    // ---- Taking a quiz ----

    /// <summary>The quiz page for the current user; null if the quiz is unknown or nobody is signed in.</summary>
    public async Task<QuizPageInfo?> GetPageAsync(ClaimsPrincipal viewer, int id, CancellationToken ct = default)
    {
        if (UserId(viewer) is not { } userId)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var quiz = await db.Quizzes.AsNoTracking().Include(q => q.Pools).FirstOrDefaultAsync(q => q.Id == id, ct);
        if (quiz is null)
        {
            return null;
        }

        var attempts = await db.QuizAttempts.AsNoTracking().Where(a => a.QuizId == id && a.UserId == userId)
            .Select(a => new { a.Id, a.StartedAt, a.SubmittedAt, a.Passed, a.Score }).ToListAsync(ct);
        var states = attempts.Select(a => new AttemptState(a.StartedAt, a.SubmittedAt, a.Passed)).ToList();
        var now = clock.UtcNow;
        var submitted = attempts.Where(a => a.SubmittedAt is not null).OrderBy(a => a.SubmittedAt).ThenBy(a => a.Id).ToList();
        var numbers = QuizAttemptRules.Numbers(submitted.Select(a => a.Passed).ToList());
        return new QuizPageInfo(quiz.Id, quiz.Name, quiz.Description, quiz.Pools.Sum(p => p.QuestionCount), quiz.PassMark,
            QuizAttemptRules.ValidPass(quiz.ValidityMinutes, states, now),
            QuizAttemptRules.AttemptsSinceLastPass(states), quiz.AttemptLimit,
            QuizAttemptRules.WaitUntil(quiz.WaitMinutes, states, now),
            QuizAttemptRules.StartProblem(quiz.AttemptLimit, quiz.WaitMinutes, states, now),
            attempts.FirstOrDefault(a => a.SubmittedAt is null)?.Id,
            submitted.Select((a, i) => new OwnAttempt(a.Id, numbers[i], a.SubmittedAt!.Value, a.Score ?? 0, a.Passed)).Reverse().ToList(),
            await MayManageAsync(viewer, ct), await MayViewResultsAsync(viewer, ct));
    }

    /// <summary>Starts an attempt with newly drawn questions, or returns the open attempt of the current user.</summary>
    public async Task<QuizStartResult> StartAsync(ClaimsPrincipal actor, int quizId, CancellationToken ct = default)
    {
        if (UserId(actor) is not { } userId)
        {
            return new QuizStartResult(0, NotFound: true);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var quiz = await db.Quizzes.AsNoTracking().Include(q => q.Pools.OrderBy(p => p.Position)).FirstOrDefaultAsync(q => q.Id == quizId, ct);
        if (quiz is null)
        {
            return new QuizStartResult(0, NotFound: true);
        }

        var attempts = await db.QuizAttempts.Where(a => a.QuizId == quizId && a.UserId == userId)
            .Select(a => new { a.Id, a.StartedAt, a.SubmittedAt, a.Passed }).ToListAsync(ct);
        if (attempts.FirstOrDefault(a => a.SubmittedAt is null) is { } open)
        {
            return new QuizStartResult(open.Id);
        }

        var now = clock.UtcNow;
        var states = attempts.Select(a => new AttemptState(a.StartedAt, a.SubmittedAt, a.Passed)).ToList();
        if (QuizAttemptRules.StartProblem(quiz.AttemptLimit, quiz.WaitMinutes, states, now) is { } problem)
        {
            return new QuizStartResult(0, problem);
        }

        var poolIds = quiz.Pools.Select(p => p.PoolId).ToList();
        var questions = await db.QuizQuestions.AsNoTracking().Where(q => poolIds.Contains(q.PoolId)).ToListAsync(ct);
        var drawn = QuizAttemptRules.Draw(
            quiz.Pools.Select(p => (p.QuestionCount, (IReadOnlyList<QuizQuestion>)questions.Where(q => q.PoolId == p.PoolId).OrderBy(q => q.Id).ToList())).ToList(),
            Random.Shared);
        var attempt = new QuizAttempt { QuizId = quizId, UserId = userId, StartedAt = now, PassMark = quiz.PassMark, Questions = drawn };
        db.QuizAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new QuizStartResult(attempt.Id);
    }

    /// <summary>
    /// An attempt of the current user, or of any user for holders of "View quiz results". Correct answers are only included for them;
    /// correct or wrong per question only once submitted.
    /// </summary>
    public async Task<AttemptView?> GetAttemptAsync(ClaimsPrincipal viewer, int attemptId, CancellationToken ct = default)
    {
        if (UserId(viewer) is not { } userId)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var attempt = await db.QuizAttempts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == attemptId, ct);
        if (attempt is null)
        {
            return null;
        }

        var own = attempt.UserId == userId;
        var results = await MayViewResultsAsync(viewer, ct);
        if (!own && !results)
        {
            return null;
        }

        var quiz = await db.Quizzes.AsNoTracking().FirstAsync(q => q.Id == attempt.QuizId, ct);
        DateTime? validUntil = null;
        if (own && attempt is { Passed: true, SubmittedAt: { } submitted } && quiz.ValidityMinutes is { } validity)
        {
            validUntil = submitted.AddMinutes(validity);
        }

        // The own attempt is shown as to any taker: no user, and no solution while it is open.
        var submittedYet = attempt.SubmittedAt is not null;
        var user = own ? null : await UserSearch.PersonAsync(db, attempt.UserId, ct);
        var withSolution = results && (submittedYet || !own);
        return new AttemptView(attempt.Id, quiz.Id, quiz.Name, user, attempt.StartedAt, attempt.SubmittedAt, attempt.Score, attempt.PassMark,
            attempt.Passed, validUntil, attempt.Questions.Select(q => View(q, submittedYet, withSolution)).ToList());
    }

    private static AttemptQuestionView View(AttemptQuestion q, bool submitted, bool withSolution) =>
        new(q.Type, q.Text, q.Parts.Select(p => p.Text).ToList(), q.Choices, q.Answer, submitted ? q.Correct : null,
            withSolution ? Solution(q) : null);

    private static List<int> Solution(AttemptQuestion q) => q.Type switch
    {
        QuizQuestionType.Ordering => Enumerable.Range(0, q.Parts.Count).OrderBy(i => q.Parts[i].Order).ToList(),
        QuizQuestionType.Dropdown => q.Parts.Select(p => p.Choice ?? -1).ToList(),
        _ => Enumerable.Range(0, q.Parts.Count).Where(i => q.Parts[i].Correct).ToList(),
    };

    /// <summary>Saves the answer to question <paramref name="index"/> of an open attempt of the current user; false if not possible.</summary>
    public async Task<bool> SaveAnswerAsync(ClaimsPrincipal actor, int attemptId, int index, IReadOnlyList<int>? answer, CancellationToken ct = default)
    {
        if (UserId(actor) is not { } userId)
        {
            return false;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var attempt = await db.QuizAttempts.FirstOrDefaultAsync(a => a.Id == attemptId && a.UserId == userId && a.SubmittedAt == null, ct);
        var list = answer?.ToList();
        if (attempt is null || index < 0 || index >= attempt.Questions.Count || !QuizAttemptRules.FitsAnswer(attempt.Questions[index], list))
        {
            return false;
        }

        var questions = attempt.Questions.ToList();
        questions[index] = questions[index] with { Answer = list };
        attempt.Questions = questions;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    /// <summary>Submits an open attempt of the current user and scores it; false if it is not open or not the user's.</summary>
    public async Task<bool> SubmitAsync(ClaimsPrincipal actor, int attemptId, CancellationToken ct = default)
    {
        if (UserId(actor) is not { } userId)
        {
            return false;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var attempt = await db.QuizAttempts.FirstOrDefaultAsync(a => a.Id == attemptId && a.UserId == userId && a.SubmittedAt == null, ct);
        if (attempt is null)
        {
            return false;
        }

        var (questions, score) = QuizAttemptRules.Score(attempt.Questions);
        attempt.Questions = questions;
        attempt.Score = score;
        attempt.Passed = score >= attempt.PassMark;
        attempt.SubmittedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    // ---- Results ----

    /// <summary>Name of the quiz for the results page; null if unknown or without "View quiz results".</summary>
    public async Task<string?> GetNameForResultsAsync(ClaimsPrincipal viewer, int quizId, CancellationToken ct = default)
    {
        if (!await MayViewResultsAsync(viewer, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Quizzes.AsNoTracking().Where(q => q.Id == quizId).Select(q => q.Name).FirstOrDefaultAsync(ct);
    }

    /// <summary>Attempts of a quiz from all users, newest first; empty without "View quiz results".</summary>
    public async Task<List<AttemptRow>> GetResultsAsync(ClaimsPrincipal viewer, int quizId, string? userId = null, AttemptFilter filter = AttemptFilter.All,
        CancellationToken ct = default)
    {
        if (!await MayViewResultsAsync(viewer, ct))
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = db.QuizAttempts.AsNoTracking().Where(a => a.QuizId == quizId);
        if (userId is not null)
        {
            query = query.Where(a => a.UserId == userId);
        }

        query = filter switch
        {
            AttemptFilter.Passed => query.Where(a => a.SubmittedAt != null && a.Passed),
            AttemptFilter.Failed => query.Where(a => a.SubmittedAt != null && !a.Passed),
            AttemptFilter.Open => query.Where(a => a.SubmittedAt == null),
            _ => query,
        };
        var rows = await query.OrderByDescending(a => a.StartedAt).ThenByDescending(a => a.Id)
            .Select(a => new { a.Id, a.UserId, a.StartedAt, a.SubmittedAt, a.Score, a.Passed }).ToListAsync(ct);
        var ids = rows.Select(r => r.UserId).Distinct().ToList();
        var people = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).Select(u => new { u.Id, u.UserName, u.FirstName, u.LastName })
            .ToDictionaryAsync(u => u.Id, u => new BookingPerson(u.Id, u.UserName ?? u.Id, UserSearch.FullName(u.FirstName, u.LastName)), ct);
        return rows.Select(r => new AttemptRow(r.Id, people.GetValueOrDefault(r.UserId) ?? new BookingPerson(r.UserId, r.UserId, null),
            r.StartedAt, r.SubmittedAt, r.Score, r.Passed)).ToList();
    }

    /// <summary>Active users whose name or email matches, for the user filter of the results.</summary>
    public async Task<List<BookingPerson>> SearchUsersAsync(string? term, CancellationToken ct = default)
    {
        if (UserSearch.NormalizeTerm(term) is not { } normalized)
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await UserSearch.ActivePeopleAsync(db, normalized, ct);
    }

    /// <summary>Deletes an attempt (holders of "View quiz results"); it no longer counts for limits, wait time or passes.</summary>
    public async Task<QuizResult> DeleteAttemptAsync(ClaimsPrincipal actor, int attemptId, CancellationToken ct = default)
    {
        if (!await MayViewResultsAsync(actor, ct))
        {
            return QuizResult.Fail(QuizIssueCode.NotAllowed);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.QuizAttempts.FirstOrDefaultAsync(a => a.Id == attemptId, ct) is not { } attempt)
        {
            return QuizResult.Fail(QuizIssueCode.NotFound);
        }

        var quiz = await db.Quizzes.AsNoTracking().Where(q => q.Id == attempt.QuizId).Select(q => q.Name).FirstAsync(ct);
        var person = await UserSearch.PersonAsync(db, attempt.UserId, ct) ?? new BookingPerson(attempt.UserId, attempt.UserId, null);
        db.QuizAttempts.Remove(attempt);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Quizzes, EventTypes.Quizzes.AttemptDeleted, EventActor.From(actor),
            new EventSubject(SubjectTypes.Quiz, attempt.QuizId.ToString(CultureInfo.InvariantCulture), quiz),
            new Dictionary<string, string> { [EventDetailKeys.UserName] = person.UserName, [EventDetailKeys.UserId] = person.Id }));
        return new QuizResult([], attemptId);
    }

    // ---- Used by event registration ----

    /// <summary>Name of quiz <paramref name="quizId"/> and the valid pass of <paramref name="userId"/> at <paramref name="utcNow"/>; null if the quiz is unknown.</summary>
    internal static async Task<QuizRequirement?> RequirementAsync(ApplicationDbContext db, int quizId, string userId, DateTime utcNow, CancellationToken ct)
    {
        var quiz = await db.Quizzes.AsNoTracking().Where(q => q.Id == quizId).Select(q => new { q.Name, q.ValidityMinutes }).FirstOrDefaultAsync(ct);
        if (quiz is null)
        {
            return null;
        }

        var passes = await db.QuizAttempts.AsNoTracking().Where(a => a.QuizId == quizId && a.UserId == userId && a.Passed && a.SubmittedAt != null)
            .Select(a => new AttemptState(a.StartedAt, a.SubmittedAt, a.Passed)).ToListAsync(ct);
        return new QuizRequirement(quizId, quiz.Name, QuizAttemptRules.ValidPass(quiz.ValidityMinutes, passes, utcNow));
    }

    private static string SubjectName(string text) => text.Length <= 100 ? text : text[..99] + "…";

    private async Task<bool> HasAsync(ClaimsPrincipal viewer, string permission, CancellationToken ct) =>
        UserId(viewer) is { } userId && await permissions.HasPermissionAsync(userId, permission, ct);

    private static string? UserId(ClaimsPrincipal viewer) => viewer.FindFirstValue(ClaimTypes.NameIdentifier);

    private Task RecordAsync(ClaimsPrincipal actor, string type, string subjectType, int id, string name) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Quizzes, type, EventActor.From(actor),
            new EventSubject(subjectType, id.ToString(CultureInfo.InvariantCulture), name)));
}
