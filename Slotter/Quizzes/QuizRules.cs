namespace Slotter.Quizzes;

public static class QuizFields
{
    public const string General = "";
    public const string Name = "Name";
    public const string Description = "Description";
    public const string Pools = "Pools";
    public const string PassMark = "PassMark";
    public const string AttemptLimit = "AttemptLimit";
    public const string WaitTime = "WaitTime";
    public const string Validity = "Validity";
    public const string Text = "Text";
    public const string Type = "Type";
    public const string Parts = "Parts";
    public const string Choices = "Choices";

    /// <summary>Number of questions of the pool row at 0-based <paramref name="index"/>.</summary>
    public static string PoolCount(int index) => $"{Pools}[{index}].Count";

    /// <summary>Text of the part at 0-based <paramref name="index"/>.</summary>
    public static string Part(int index) => $"{Parts}[{index}]";

    /// <summary>Text of the choice at 0-based <paramref name="index"/>.</summary>
    public static string Choice(int index) => $"{Choices}[{index}]";
}

/// <summary>Validation problem; UI text from resx <c>Quiz_Issue_{Code}</c>.</summary>
public enum QuizIssueCode
{
    NameRequired,
    NameTooLong,
    NameTaken,
    DescriptionTooLong,
    TextRequired,
    TextTooLong,
    PartRequired,
    PartTooLong,
    PartCount,
    ItemCount,
    ChoiceCount,
    OneCorrect,
    AnyCorrect,
    ChoiceMissing,
    PoolsRequired,
    PoolTwice,
    PoolNotFound,
    CountOutOfRange,
    TooManyQuestions,
    PassMarkOutOfRange,
    AttemptLimitOutOfRange,
    WaitTimeOutOfRange,
    ValidityOutOfRange,

    /// <summary>A pool still used by a quiz; <see cref="QuizIssue.Name"/> names the quiz.</summary>
    PoolInUse,

    /// <summary>A quiz required by a scheduled event that has not ended; <see cref="QuizIssue.Name"/> names the event.</summary>
    QuizInUse,
    NotFound,
    NotAllowed,
}

/// <param name="Name">Name for the message, e.g. the quiz that uses a pool.</param>
public sealed record QuizIssue(QuizIssueCode Code, string Field = QuizFields.General, string? Name = null);

/// <summary>Pool selection of a quiz to save.</summary>
public sealed record QuizPoolInput(int PoolId, int QuestionCount);

/// <summary>Validation of pools, questions and quizzes; free of EF Core and UI so it can be unit-tested.</summary>
public static class QuizRules
{
    /// <summary>Trims the name and returns its problems (uniqueness is checked against the database).</summary>
    public static List<QuizIssue> ValidateName(ref string name, int maxLength)
    {
        name = (name ?? "").Trim();
        return name.Length == 0 ? [new(QuizIssueCode.NameRequired, QuizFields.Name)]
            : name.Length > maxLength ? [new(QuizIssueCode.NameTooLong, QuizFields.Name)]
            : [];
    }

    /// <summary>Trims text, parts and choices, drops empty choices of other types, and returns the problems of the question.</summary>
    public static List<QuizIssue> NormalizeAndValidate(QuizQuestion question)
    {
        var issues = new List<QuizIssue>();
        question.Text = (question.Text ?? "").Trim();
        if (question.Text.Length == 0)
        {
            issues.Add(new(QuizIssueCode.TextRequired, QuizFields.Text));
        }
        else if (question.Text.Length > QuizQuestion.TextMaxLength)
        {
            issues.Add(new(QuizIssueCode.TextTooLong, QuizFields.Text));
        }

        var dropdown = question.Type == QuizQuestionType.Dropdown;
        question.Choices = dropdown ? question.Choices.Select(c => (c ?? "").Trim()).ToList() : [];
        question.Parts = question.Parts.Select(p => p with
        {
            Text = (p.Text ?? "").Trim(),
            Correct = question.Type is QuizQuestionType.SingleChoice or QuizQuestionType.MultipleChoice && p.Correct,
            Choice = dropdown ? p.Choice : null,
        }).ToList();

        for (var i = 0; i < question.Parts.Count; i++)
        {
            if (TextIssue(question.Parts[i].Text) is { } code)
            {
                issues.Add(new(code, QuizFields.Part(i)));
            }
        }

        var min = dropdown ? QuizQuestion.MinItems : QuizQuestion.MinParts;
        if (question.Parts.Count < min || question.Parts.Count > QuizQuestion.MaxParts)
        {
            issues.Add(new(dropdown ? QuizIssueCode.ItemCount : QuizIssueCode.PartCount, QuizFields.Parts));
        }

        switch (question.Type)
        {
            case QuizQuestionType.SingleChoice when question.Parts.Count(p => p.Correct) != 1:
                issues.Add(new(QuizIssueCode.OneCorrect, QuizFields.Parts));
                break;
            case QuizQuestionType.MultipleChoice when !question.Parts.Any(p => p.Correct):
                issues.Add(new(QuizIssueCode.AnyCorrect, QuizFields.Parts));
                break;
            case QuizQuestionType.Dropdown:
                for (var i = 0; i < question.Choices.Count; i++)
                {
                    if (TextIssue(question.Choices[i]) is { } code)
                    {
                        issues.Add(new(code, QuizFields.Choice(i)));
                    }
                }

                if (question.Choices.Count < QuizQuestion.MinParts || question.Choices.Count > QuizQuestion.MaxParts)
                {
                    issues.Add(new(QuizIssueCode.ChoiceCount, QuizFields.Choices));
                }

                for (var i = 0; i < question.Parts.Count; i++)
                {
                    if (question.Parts[i].Choice is not { } choice || choice < 0 || choice >= question.Choices.Count)
                    {
                        issues.Add(new(QuizIssueCode.ChoiceMissing, QuizFields.Part(i)));
                    }
                }

                break;
        }

        return issues;
    }

    private static QuizIssueCode? TextIssue(string text) =>
        text.Length == 0 ? QuizIssueCode.PartRequired : text.Length > QuizQuestion.PartMaxLength ? QuizIssueCode.PartTooLong : null;

    /// <summary>
    /// Trims name and description and returns the problems of the quiz settings. <paramref name="poolSizes"/> maps the pools that exist to
    /// their number of questions.
    /// </summary>
    public static List<QuizIssue> NormalizeAndValidate(Quiz quiz, IReadOnlyList<QuizPoolInput> pools, IReadOnlyDictionary<int, int> poolSizes)
    {
        var name = quiz.Name;
        var issues = ValidateName(ref name, Quiz.NameMaxLength);
        quiz.Name = name;
        quiz.Description = string.IsNullOrWhiteSpace(quiz.Description) ? null : quiz.Description.Trim();
        if (quiz.Description is { Length: > Quiz.DescriptionMaxLength })
        {
            issues.Add(new(QuizIssueCode.DescriptionTooLong, QuizFields.Description));
        }

        if (pools.Count == 0)
        {
            issues.Add(new(QuizIssueCode.PoolsRequired, QuizFields.Pools));
        }
        else if (pools.Select(p => p.PoolId).Distinct().Count() != pools.Count)
        {
            issues.Add(new(QuizIssueCode.PoolTwice, QuizFields.Pools));
        }

        for (var i = 0; i < pools.Count; i++)
        {
            if (!poolSizes.TryGetValue(pools[i].PoolId, out var size))
            {
                issues.Add(new(QuizIssueCode.PoolNotFound, QuizFields.PoolCount(i)));
            }
            else if (pools[i].QuestionCount < 1 || pools[i].QuestionCount > size)
            {
                issues.Add(new(QuizIssueCode.CountOutOfRange, QuizFields.PoolCount(i)));
            }
        }

        if (pools.Sum(p => (long)Math.Max(0, p.QuestionCount)) > Quiz.MaxQuestions)
        {
            issues.Add(new(QuizIssueCode.TooManyQuestions, QuizFields.Pools));
        }

        if (quiz.PassMark is < 1 or > 100)
        {
            issues.Add(new(QuizIssueCode.PassMarkOutOfRange, QuizFields.PassMark));
        }

        if (quiz.AttemptLimit is < 1 or > Quiz.MaxAttemptLimit)
        {
            issues.Add(new(QuizIssueCode.AttemptLimitOutOfRange, QuizFields.AttemptLimit));
        }

        if (quiz.WaitMinutes is < 1 or > Quiz.MaxWaitMinutes)
        {
            issues.Add(new(QuizIssueCode.WaitTimeOutOfRange, QuizFields.WaitTime));
        }

        if (quiz.ValidityMinutes is < 1 or > Quiz.MaxValidityMinutes)
        {
            issues.Add(new(QuizIssueCode.ValidityOutOfRange, QuizFields.Validity));
        }

        return issues;
    }
}
