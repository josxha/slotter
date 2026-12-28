namespace Slotter.Quizzes;

/// <summary>Reason an attempt cannot start.</summary>
public enum QuizStartProblem
{
    NoAttemptsLeft,

    /// <summary>The wait time after the last failed attempt has not passed.</summary>
    Wait,
}

/// <summary>What the rules need of an attempt. Times are UTC.</summary>
public sealed record AttemptState(DateTime StartedAt, DateTime? SubmittedAt, bool Passed);

/// <summary>A valid pass: <see cref="Until"/> is null if it never expires.</summary>
public sealed record QuizPass(DateTime SubmittedAt, DateTime? Until);

/// <summary>Attempt limit, wait time and pass validity; free of EF Core and UI so it can be unit-tested.</summary>
public static class QuizAttemptRules
{
    /// <summary>Attempts submitted after the last passed attempt (all if none passed), open attempts included.</summary>
    public static int AttemptsSinceLastPass(IReadOnlyCollection<AttemptState> attempts)
    {
        var lastPass = attempts.Where(a => a is { Passed: true, SubmittedAt: not null }).Select(a => a.SubmittedAt).Max();
        return attempts.Count(a => lastPass is null || a.SubmittedAt is null || a.SubmittedAt > lastPass);
    }

    /// <summary>Attempts left before the limit; null if the quiz has no limit.</summary>
    public static int? AttemptsLeft(int? limit, IReadOnlyCollection<AttemptState> attempts) =>
        limit is { } l ? Math.Max(0, l - AttemptsSinceLastPass(attempts)) : null;

    /// <summary>
    /// Number of each submitted attempt, counted from 1 after each pass (the pass keeps its number), in the order of
    /// <paramref name="submitted"/>, which must be oldest first.
    /// </summary>
    public static List<int> Numbers(IReadOnlyList<bool> submitted)
    {
        var numbers = new List<int>(submitted.Count);
        var next = 1;
        foreach (var passed in submitted)
        {
            numbers.Add(next);
            next = passed ? 1 : next + 1;
        }

        return numbers;
    }

    /// <summary>UTC time from which the next attempt may start after a failed one; null if there is no wait.</summary>
    public static DateTime? WaitUntil(int? waitMinutes, IReadOnlyCollection<AttemptState> attempts, DateTime now)
    {
        var last = attempts.Where(a => a.SubmittedAt is not null).MaxBy(a => a.SubmittedAt);
        if (waitMinutes is not { } wait || last is not { Passed: false, SubmittedAt: { } submitted })
        {
            return null;
        }

        var until = submitted.AddMinutes(wait);
        return until > now ? until : null;
    }

    /// <summary>Null if the user may start an attempt now or continue an open one.</summary>
    public static QuizStartProblem? StartProblem(int? limit, int? waitMinutes, IReadOnlyCollection<AttemptState> attempts, DateTime now)
    {
        if (attempts.Any(a => a.SubmittedAt is null))
        {
            return null;
        }

        if (AttemptsLeft(limit, attempts) == 0)
        {
            return QuizStartProblem.NoAttemptsLeft;
        }

        return WaitUntil(waitMinutes, attempts, now) is null ? null : QuizStartProblem.Wait;
    }

    /// <summary>The newest passed attempt if it is still valid at <paramref name="now"/>; otherwise null.</summary>
    public static QuizPass? ValidPass(int? validityMinutes, IEnumerable<AttemptState> attempts, DateTime now)
    {
        var last = attempts.Where(a => a is { Passed: true, SubmittedAt: not null }).Select(a => a.SubmittedAt!.Value).DefaultIfEmpty().Max();
        if (last == default)
        {
            return null;
        }

        if (validityMinutes is not { } validity)
        {
            return new QuizPass(last, null);
        }

        var until = last.AddMinutes(validity);
        return until > now ? new QuizPass(last, until) : null;
    }

    /// <summary>
    /// Draws the questions of an attempt: <c>count</c> different questions from each pool at random (all if the pool has fewer), in random
    /// order, with options, items and choices in random order. An ordering question is never shown in its correct order.
    /// </summary>
    public static List<AttemptQuestion> Draw(IReadOnlyList<(int Count, IReadOnlyList<QuizQuestion> Questions)> pools, Random random)
    {
        var drawn = new List<QuizQuestion>();
        foreach (var (count, questions) in pools)
        {
            var shuffled = questions.ToArray();
            random.Shuffle(shuffled);
            drawn.AddRange(shuffled.Take(count));
        }

        var all = drawn.ToArray();
        random.Shuffle(all);
        return all.Select(q => Prepare(q, random)).ToList();
    }

    private static AttemptQuestion Prepare(QuizQuestion question, Random random)
    {
        var choiceOrder = Enumerable.Range(0, question.Choices.Count).ToArray();
        random.Shuffle(choiceOrder);
        var newChoiceIndex = new int[choiceOrder.Length];
        for (var i = 0; i < choiceOrder.Length; i++)
        {
            newChoiceIndex[choiceOrder[i]] = i;
        }

        var order = Enumerable.Range(0, question.Parts.Count).ToArray();
        random.Shuffle(order);
        if (question.Type == QuizQuestionType.Ordering && order.Length > 1 && order.SequenceEqual(Enumerable.Range(0, order.Length)))
        {
            // Swapping two items is enough to leave the correct order; it keeps the draw random otherwise.
            var i = random.Next(order.Length - 1);
            (order[i], order[i + 1]) = (order[i + 1], order[i]);
        }

        var parts = order.Select(i =>
        {
            var part = question.Parts[i];
            return new AttemptPart(part.Text, part.Correct, i, part.Choice is { } c && c >= 0 && c < newChoiceIndex.Length ? newChoiceIndex[c] : null);
        }).ToList();
        return new AttemptQuestion(question.Type, question.Text, parts,
            choiceOrder.Select(i => question.Choices[i]).ToList());
    }

    /// <summary>Whether the question has an answer to submit; an ordering question always has one (the order shown).</summary>
    public static bool IsAnswered(AttemptQuestion question) => IsAnswered(question.Type, question.Answer, question.Parts.Count);

    /// <summary>Whether <paramref name="answer"/> to a question of <paramref name="type"/> with <paramref name="parts"/> options or items is complete.</summary>
    public static bool IsAnswered(QuizQuestionType type, IReadOnlyList<int>? answer, int parts) => type switch
    {
        QuizQuestionType.Ordering => true,
        QuizQuestionType.Dropdown => answer is not null && answer.Count == parts && answer.All(c => c >= 0),
        _ => answer is { Count: > 0 },
    };

    /// <summary>Whether the answer of <paramref name="question"/> is fully correct; unanswered counts as wrong.</summary>
    public static bool IsCorrect(AttemptQuestion question)
    {
        var answer = question.Answer;
        switch (question.Type)
        {
            case QuizQuestionType.SingleChoice:
                return answer is [var chosen] && chosen >= 0 && chosen < question.Parts.Count && question.Parts[chosen].Correct;
            case QuizQuestionType.MultipleChoice:
                var correct = Enumerable.Range(0, question.Parts.Count).Where(i => question.Parts[i].Correct).ToHashSet();
                return answer is not null && correct.SetEquals(answer);
            case QuizQuestionType.Ordering:
                var given = answer ?? Enumerable.Range(0, question.Parts.Count).ToList();
                return given.Count == question.Parts.Count && given.Distinct().Count() == given.Count
                       && given.Select((part, position) => part >= 0 && part < question.Parts.Count && question.Parts[part].Order == position).All(ok => ok);
            case QuizQuestionType.Dropdown:
                return answer is not null && answer.Count == question.Parts.Count
                       && question.Parts.Select((part, i) => part.Choice == answer[i]).All(ok => ok);
            default:
                return false;
        }
    }

    /// <summary>Whether <paramref name="answer"/> has the shape the question type takes; null (no answer) always fits.</summary>
    public static bool FitsAnswer(AttemptQuestion question, List<int>? answer)
    {
        if (answer is null)
        {
            return true;
        }

        var parts = question.Parts.Count;
        return question.Type switch
        {
            QuizQuestionType.SingleChoice => answer.Count <= 1 && answer.All(i => i >= 0 && i < parts),
            QuizQuestionType.MultipleChoice => answer.Distinct().Count() == answer.Count && answer.All(i => i >= 0 && i < parts),
            QuizQuestionType.Ordering => answer.Count == parts && answer.Order().SequenceEqual(Enumerable.Range(0, parts)),
            QuizQuestionType.Dropdown => answer.Count == parts && answer.All(c => c >= -1 && c < question.Choices.Count),
            _ => false,
        };
    }

    /// <summary>Marks each question correct or wrong and returns the score in percent, rounded down.</summary>
    public static (List<AttemptQuestion> Questions, int Score) Score(IReadOnlyList<AttemptQuestion> questions)
    {
        var scored = questions.Select(q => q with { Correct = IsCorrect(q) }).ToList();
        var score = scored.Count == 0 ? 0 : scored.Count(q => q.Correct == true) * 100 / scored.Count;
        return (scored, score);
    }
}
