namespace Slotter.Quizzes;

public enum QuizQuestionType
{
    /// <summary>Options, exactly one correct.</summary>
    SingleChoice,

    /// <summary>Options, at least one correct; correct only if exactly the correct options are chosen.</summary>
    MultipleChoice,

    /// <summary>Items stored in their correct order.</summary>
    Ordering,

    /// <summary>Items, each answered with one of the question's choices.</summary>
    Dropdown,
}

/// <summary>
/// An option (single and multiple choice: <see cref="Correct"/>), an item in its correct order (ordering) or an item with the index of its
/// correct choice in <see cref="QuizQuestion.Choices"/> (dropdown: <see cref="Choice"/>).
/// </summary>
public sealed record QuizQuestionPart(string Text, bool Correct = false, int? Choice = null);

/// <summary>A named set of questions that quizzes draw from.</summary>
public class QuestionPool
{
    public const int NameMaxLength = 100;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>UTC of the last save.</summary>
    public DateTime ChangedAt { get; set; }

    public List<QuizQuestion> Questions { get; set; } = [];
}

public class QuizQuestion
{
    public const int TextMaxLength = 1000;
    public const int PartMaxLength = 200;
    public const int MinParts = 2;
    public const int MaxParts = 10;
    public const int MinItems = 1;

    public int Id { get; set; }

    public int PoolId { get; set; }

    public QuizQuestionType Type { get; set; }

    public string Text { get; set; } = "";

    /// <summary>Options or items, see <see cref="QuizQuestionPart"/>.</summary>
    public List<QuizQuestionPart> Parts { get; set; } = [];

    /// <summary>Choices of a dropdown question; empty for other types.</summary>
    public List<string> Choices { get; set; } = [];

    /// <summary>UTC of the last save.</summary>
    public DateTime ChangedAt { get; set; }
}

/// <summary>A quiz draws <see cref="QuizPool.QuestionCount"/> random questions from each of its pools.</summary>
public class Quiz
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 2000;
    public const int MaxQuestions = 100;
    public const int DefaultPassMark = 80;
    public const int MaxAttemptLimit = 100;
    public const int MaxWaitMinutes = 365 * 24 * 60;
    public const int MaxValidityMinutes = 3650 * 24 * 60;

    public int Id { get; set; }

    public string Name { get; set; } = "";

    public string? Description { get; set; }

    /// <summary>Share of correct questions in percent (1–100) an attempt needs to pass.</summary>
    public int PassMark { get; set; } = DefaultPassMark;

    /// <summary>Attempts allowed after the last pass; null = unlimited.</summary>
    public int? AttemptLimit { get; set; }

    /// <summary>Minutes after a failed attempt before the next one may start; null = no wait.</summary>
    public int? WaitMinutes { get; set; }

    /// <summary>Minutes a pass stays valid after submitting; null = forever.</summary>
    public int? ValidityMinutes { get; set; }

    /// <summary>UTC of the last save.</summary>
    public DateTime ChangedAt { get; set; }

    /// <summary>Ordered by <see cref="QuizPool.Position"/>.</summary>
    public List<QuizPool> Pools { get; set; } = [];
}

public class QuizPool
{
    public int QuizId { get; set; }

    public int PoolId { get; set; }

    /// <summary>0-based order as entered.</summary>
    public int Position { get; set; }

    public int QuestionCount { get; set; }

    public QuestionPool? Pool { get; set; }
}

/// <summary>
/// An option or item of a drawn question in the order shown. <see cref="Order"/> is its position in the stored question (the correct
/// position of an ordering item); <see cref="Choice"/> is the index of the correct choice in <see cref="AttemptQuestion.Choices"/>.
/// </summary>
public sealed record AttemptPart(string Text, bool Correct, int Order, int? Choice);

/// <summary>A question as drawn into an attempt, with the answer given.</summary>
/// <param name="QuestionId">The stored question; it may be changed or deleted later without changing the attempt.</param>
/// <param name="Answer">
/// Indexes into <see cref="Parts"/> (single and multiple choice: the chosen options; ordering: the parts in the order given) or, for
/// dropdown, per part the chosen index into <see cref="Choices"/> (-1 = none). Null = not answered.
/// </param>
/// <param name="Correct">Set when the attempt is submitted.</param>
public sealed record AttemptQuestion(
    int QuestionId,
    int PoolId,
    QuizQuestionType Type,
    string Text,
    List<AttemptPart> Parts,
    List<string> Choices,
    List<int>? Answer = null,
    bool? Correct = null);

/// <summary>One try of a user at a quiz. Holds its questions as drawn, so later changes do not change it.</summary>
public class QuizAttempt
{
    public int Id { get; set; }

    public int QuizId { get; set; }

    public string UserId { get; set; } = "";

    /// <summary>UTC.</summary>
    public DateTime StartedAt { get; set; }

    /// <summary>UTC; null while the attempt is open.</summary>
    public DateTime? SubmittedAt { get; set; }

    /// <summary>Pass mark of the quiz when the attempt started.</summary>
    public int PassMark { get; set; }

    /// <summary>Percent of correct questions, rounded down; null while open.</summary>
    public int? Score { get; set; }

    public bool Passed { get; set; }

    public List<AttemptQuestion> Questions { get; set; } = [];
}
