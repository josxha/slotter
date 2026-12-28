using Slotter.Quizzes;

namespace Slotter.Tests.Quizzes;

public sealed class QuizAttemptRulesTests
{
    private static readonly DateTime Now = new(2027, 3, 10, 9, 0, 0, DateTimeKind.Utc);

    private static AttemptState Failed(int minutesAgo) => new(Now.AddMinutes(-minutesAgo - 5), Now.AddMinutes(-minutesAgo), false);

    private static AttemptState Passed(int minutesAgo) => new(Now.AddMinutes(-minutesAgo - 5), Now.AddMinutes(-minutesAgo), true);

    private static AttemptState Open() => new(Now.AddMinutes(-1), null, false);

    [Fact]
    public void Attempts_count_since_the_last_pass()
    {
        AttemptState[] attempts = [Failed(300), Passed(200), Failed(100), Open()];
        Assert.Equal(2, QuizAttemptRules.AttemptsSinceLastPass(attempts));
        Assert.Equal(1, QuizAttemptRules.AttemptsLeft(3, attempts));
        Assert.Null(QuizAttemptRules.AttemptsLeft(null, attempts));
        Assert.Equal(0, QuizAttemptRules.AttemptsLeft(1, attempts));
        Assert.Equal([1, 2, 1, 1, 2], QuizAttemptRules.Numbers([false, true, true, false, false]));
    }

    [Fact]
    public void No_attempts_left_stops_starting_but_not_continuing()
    {
        AttemptState[] failed = [Failed(30), Failed(20), Failed(10)];
        Assert.Equal(QuizStartProblem.NoAttemptsLeft, QuizAttemptRules.StartProblem(3, null, failed, Now));
        Assert.Null(QuizAttemptRules.StartProblem(3, null, [Failed(20), Failed(10), Open()], Now));
        Assert.Null(QuizAttemptRules.StartProblem(4, null, failed, Now));
    }

    [Fact]
    public void Wait_after_a_failed_attempt()
    {
        Assert.Equal(Now.AddMinutes(50), QuizAttemptRules.WaitUntil(60, [Failed(10)], Now));
        Assert.Equal(QuizStartProblem.Wait, QuizAttemptRules.StartProblem(null, 60, [Failed(10)], Now));
        Assert.Null(QuizAttemptRules.WaitUntil(60, [Failed(60)], Now));
        Assert.Null(QuizAttemptRules.WaitUntil(60, [Failed(30), Passed(10)], Now));
        Assert.Null(QuizAttemptRules.WaitUntil(null, [Failed(10)], Now));
        Assert.Null(QuizAttemptRules.StartProblem(null, 60, [Failed(60)], Now));
    }

    [Fact]
    public void Pass_validity()
    {
        Assert.Null(QuizAttemptRules.ValidPass(null, [Failed(10)], Now));
        Assert.Equal(new QuizPass(Now.AddMinutes(-10), null), QuizAttemptRules.ValidPass(null, [Passed(500), Passed(10), Failed(5)], Now));
        Assert.Equal(new QuizPass(Now.AddMinutes(-10), Now.AddMinutes(50)), QuizAttemptRules.ValidPass(60, [Passed(10)], Now));
        Assert.Null(QuizAttemptRules.ValidPass(60, [Passed(60)], Now));
    }

    private static QuizQuestion Question(int id, QuizQuestionType type, int parts = 4, int poolId = 1) => new()
    {
        Id = id, PoolId = poolId, Type = type, Text = $"Question {id}",
        Parts = Enumerable.Range(0, parts).Select(i => new QuizQuestionPart($"Part {i}", i == 1, type == QuizQuestionType.Dropdown ? i % 3 : null)).ToList(),
        Choices = type == QuizQuestionType.Dropdown ? ["A", "B", "C"] : [],
    };

    [Fact]
    public void Draw_takes_the_count_from_each_pool()
    {
        var first = Enumerable.Range(1, 10).Select(i => Question(i, QuizQuestionType.SingleChoice)).ToList();
        var second = Enumerable.Range(11, 3).Select(i => Question(i, QuizQuestionType.MultipleChoice, poolId: 2)).ToList();
        var drawn = QuizAttemptRules.Draw([(4, first), (5, second)], new Random(1));
        Assert.Equal(7, drawn.Count);
        var ids = drawn.Select(q => int.Parse(q.Text["Question ".Length..], System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(4, ids.Count(i => i <= 10));
        Assert.Equal(3, ids.Count(i => i > 10));
        Assert.Equal(drawn.Count, ids.Distinct().Count());
        Assert.All(drawn, q => Assert.Single(q.Parts, p => p.Correct));
        Assert.All(drawn, q => Assert.Null(q.Answer));
    }

    [Fact]
    public void Ordering_is_never_drawn_in_the_correct_order()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var question = Assert.Single(QuizAttemptRules.Draw([(1, [Question(1, QuizQuestionType.Ordering, 2)])], new Random(seed)));
            Assert.False(QuizAttemptRules.IsCorrect(question));
            Assert.Equal([0, 1], question.Parts.Select(p => p.Order).Order());
        }
    }

    [Fact]
    public void Dropdown_choices_keep_their_meaning_after_shuffling()
    {
        var source = Question(1, QuizQuestionType.Dropdown, 5);
        for (var seed = 0; seed < 20; seed++)
        {
            var question = Assert.Single(QuizAttemptRules.Draw([(1, [source])], new Random(seed)));
            foreach (var part in question.Parts)
            {
                var original = source.Parts[part.Order];
                Assert.Equal(source.Choices[original.Choice!.Value], question.Choices[part.Choice!.Value]);
            }
        }
    }

    private static AttemptQuestion Shown(QuizQuestionType type, List<int>? answer, params (bool Correct, int Order, int? Choice)[] parts) =>
        new(type, "Question", parts.Select((p, i) => new AttemptPart($"Part {i}", p.Correct, p.Order, p.Choice)).ToList(), ["A", "B"], answer);

    [Fact]
    public void Answers_are_checked_per_type()
    {
        (bool, int, int?)[] choice = [(false, 0, null), (true, 1, null), (true, 2, null)];
        Assert.True(QuizAttemptRules.IsCorrect(Shown(QuizQuestionType.SingleChoice, [1], choice)));
        Assert.False(QuizAttemptRules.IsCorrect(Shown(QuizQuestionType.SingleChoice, [0], choice)));
        Assert.False(QuizAttemptRules.IsCorrect(Shown(QuizQuestionType.SingleChoice, null, choice)));
        Assert.True(QuizAttemptRules.IsCorrect(Shown(QuizQuestionType.MultipleChoice, [2, 1], choice)));
        Assert.False(QuizAttemptRules.IsCorrect(Shown(QuizQuestionType.MultipleChoice, [1], choice)));
        Assert.False(QuizAttemptRules.IsCorrect(Shown(QuizQuestionType.MultipleChoice, null, choice)));

        (bool, int, int?)[] order = [(false, 2, null), (false, 0, null), (false, 1, null)];
        Assert.True(QuizAttemptRules.IsCorrect(Shown(QuizQuestionType.Ordering, [1, 2, 0], order)));
        Assert.False(QuizAttemptRules.IsCorrect(Shown(QuizQuestionType.Ordering, null, order)));
        Assert.True(QuizAttemptRules.IsAnswered(Shown(QuizQuestionType.Ordering, null, order)));

        (bool, int, int?)[] dropdown = [(false, 0, 1), (false, 1, 0)];
        Assert.True(QuizAttemptRules.IsCorrect(Shown(QuizQuestionType.Dropdown, [1, 0], dropdown)));
        Assert.False(QuizAttemptRules.IsCorrect(Shown(QuizQuestionType.Dropdown, [1, -1], dropdown)));
        Assert.False(QuizAttemptRules.IsAnswered(Shown(QuizQuestionType.Dropdown, [1, -1], dropdown)));
        Assert.True(QuizAttemptRules.IsAnswered(Shown(QuizQuestionType.Dropdown, [1, 1], dropdown)));
        Assert.False(QuizAttemptRules.IsAnswered(Shown(QuizQuestionType.SingleChoice, [], choice)));
        Assert.False(QuizAttemptRules.IsAnswered(QuizQuestionType.SingleChoice, null, 2));
        Assert.True(QuizAttemptRules.IsAnswered(QuizQuestionType.MultipleChoice, [1], 2));
        Assert.False(QuizAttemptRules.IsCorrect(Shown((QuizQuestionType)99, [0], choice)));
    }

    [Fact]
    public void Answer_shape_must_fit_the_type()
    {
        (bool, int, int?)[] three = [(false, 0, 0), (true, 1, 1), (false, 2, 0)];
        Assert.True(QuizAttemptRules.FitsAnswer(Shown(QuizQuestionType.SingleChoice, null, three), null));
        Assert.True(QuizAttemptRules.FitsAnswer(Shown(QuizQuestionType.SingleChoice, null, three), [2]));
        Assert.False(QuizAttemptRules.FitsAnswer(Shown(QuizQuestionType.SingleChoice, null, three), [0, 1]));
        Assert.False(QuizAttemptRules.FitsAnswer(Shown(QuizQuestionType.SingleChoice, null, three), [3]));
        Assert.True(QuizAttemptRules.FitsAnswer(Shown(QuizQuestionType.MultipleChoice, null, three), [0, 2]));
        Assert.False(QuizAttemptRules.FitsAnswer(Shown(QuizQuestionType.MultipleChoice, null, three), [0, 0]));
        Assert.True(QuizAttemptRules.FitsAnswer(Shown(QuizQuestionType.Ordering, null, three), [2, 0, 1]));
        Assert.False(QuizAttemptRules.FitsAnswer(Shown(QuizQuestionType.Ordering, null, three), [0, 0, 1]));
        Assert.True(QuizAttemptRules.FitsAnswer(Shown(QuizQuestionType.Dropdown, null, three), [1, -1, 0]));
        Assert.False(QuizAttemptRules.FitsAnswer(Shown(QuizQuestionType.Dropdown, null, three), [2, 0, 0]));
        Assert.False(QuizAttemptRules.FitsAnswer(Shown((QuizQuestionType)99, null, three), [0]));
    }

    [Fact]
    public void Score_is_rounded_down()
    {
        (bool, int, int?)[] parts = [(true, 0, null), (false, 1, null)];
        var questions = new int[][] { [0], [0], [1] }.Select(a => Shown(QuizQuestionType.SingleChoice, a.ToList(), parts)).ToList();
        var (scored, score) = QuizAttemptRules.Score(questions);
        Assert.Equal(66, score);
        Assert.Equal([true, true, false], scored.Select(q => q.Correct!.Value));
        Assert.Equal(0, QuizAttemptRules.Score([]).Score);
    }
}
