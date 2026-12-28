using Slotter.Quizzes;

namespace Slotter.Tests.Quizzes;

public sealed class QuizRulesTests
{
    internal static QuizQuestion Single(string text = "Which glasses protect against the laser?", int correct = 0, params string[] options) => new()
    {
        Type = QuizQuestionType.SingleChoice,
        Text = text,
        Parts = (options.Length == 0 ? ["Safety glasses", "Sunglasses", "None"] : options).Select((o, i) => new QuizQuestionPart(o, i == correct)).ToList(),
    };

    private static QuizIssueCode[] Codes(IEnumerable<QuizIssue> issues) => issues.Select(i => i.Code).ToArray();

    [Theory]
    [InlineData("  Laser safety ", "Laser safety", new QuizIssueCode[0])]
    [InlineData("   ", "", new[] { QuizIssueCode.NameRequired })]
    public void Names_are_trimmed_and_required(string input, string expected, QuizIssueCode[] codes)
    {
        var name = input;
        Assert.Equal(codes, Codes(QuizRules.ValidateName(ref name, 100)));
        Assert.Equal(expected, name);
    }

    [Fact]
    public void Long_names_are_rejected()
    {
        var name = new string('a', 101);
        Assert.Equal([QuizIssueCode.NameTooLong], Codes(QuizRules.ValidateName(ref name, 100)));
    }

    [Fact]
    public void Valid_single_choice_question_is_trimmed()
    {
        var question = Single("  Which glasses?  ", 0, " Safety glasses ", "Sunglasses");
        question.Choices = ["left over"];
        Assert.Empty(QuizRules.NormalizeAndValidate(question));
        Assert.Equal("Which glasses?", question.Text);
        Assert.Equal("Safety glasses", question.Parts[0].Text);
        Assert.Empty(question.Choices);
    }

    [Fact]
    public void Single_choice_needs_exactly_one_correct_option()
    {
        var question = Single();
        question.Parts = question.Parts.Select(p => p with { Correct = true }).ToList();
        Assert.Equal([QuizIssueCode.OneCorrect], Codes(QuizRules.NormalizeAndValidate(question)));
    }

    [Fact]
    public void Multiple_choice_needs_a_correct_option()
    {
        var question = Single();
        question.Type = QuizQuestionType.MultipleChoice;
        question.Parts = question.Parts.Select(p => p with { Correct = false }).ToList();
        Assert.Equal([QuizIssueCode.AnyCorrect], Codes(QuizRules.NormalizeAndValidate(question)));
    }

    [Fact]
    public void Text_and_parts_are_required_and_limited()
    {
        var question = new QuizQuestion
        {
            Type = QuizQuestionType.Ordering, Text = new string('x', QuizQuestion.TextMaxLength + 1),
            Parts = [new(""), new(new string('y', QuizQuestion.PartMaxLength + 1))],
        };
        var issues = QuizRules.NormalizeAndValidate(question);
        Assert.Equal([QuizIssueCode.TextTooLong, QuizIssueCode.PartRequired, QuizIssueCode.PartTooLong], Codes(issues));
        Assert.Equal([QuizFields.Text, QuizFields.Part(0), QuizFields.Part(1)], issues.Select(i => i.Field));
        Assert.Contains(QuizIssueCode.TextRequired, Codes(QuizRules.NormalizeAndValidate(new QuizQuestion { Type = QuizQuestionType.Ordering, Text = " ", Parts = [new("a"), new("b")] })));
    }

    [Theory]
    [InlineData(QuizQuestionType.SingleChoice, 1, QuizIssueCode.PartCount)]
    [InlineData(QuizQuestionType.Ordering, 11, QuizIssueCode.PartCount)]
    [InlineData(QuizQuestionType.Dropdown, 0, QuizIssueCode.ItemCount)]
    public void Number_of_parts_is_limited(QuizQuestionType type, int count, QuizIssueCode code)
    {
        var question = new QuizQuestion
        {
            Type = type, Text = "Order the steps",
            Parts = Enumerable.Range(0, count).Select(i => new QuizQuestionPart($"Step {i}", i == 0, 0)).ToList(),
            Choices = ["Yes", "No"],
        };
        Assert.Contains(code, Codes(QuizRules.NormalizeAndValidate(question)));
    }

    [Fact]
    public void Dropdown_needs_choices_and_a_choice_per_item()
    {
        var question = new QuizQuestion
        {
            Type = QuizQuestionType.Dropdown, Text = "Match the material",
            Parts = [new("Plywood", true, 0), new("PVC", false, null), new("Acrylic", false, 5)],
            Choices = ["Allowed"],
        };
        var issues = QuizRules.NormalizeAndValidate(question);
        Assert.Equal([QuizIssueCode.ChoiceCount, QuizIssueCode.ChoiceMissing, QuizIssueCode.ChoiceMissing], Codes(issues));
        Assert.False(question.Parts[0].Correct);

        question.Choices = ["Allowed", " "];
        question.Parts = [new("Plywood", false, 0), new("PVC", false, 1)];
        var blank = QuizRules.NormalizeAndValidate(question);
        Assert.Equal(QuizFields.Choice(1), Assert.Single(blank).Field);
    }

    [Fact]
    public void Other_types_drop_choices()
    {
        var question = new QuizQuestion
        {
            Type = QuizQuestionType.Ordering, Text = "Order the steps", Parts = [new("Focus", true, 2), new("Cut")], Choices = ["x"],
        };
        Assert.Empty(QuizRules.NormalizeAndValidate(question));
        Assert.Empty(question.Choices);
        Assert.All(question.Parts, p => Assert.Equal((false, (int?)null), (p.Correct, p.Choice)));
    }

    private static Quiz ValidQuiz() => new() { Name = " Laser safety ", Description = "  ", PassMark = 80 };

    private static readonly Dictionary<int, int> Sizes = new() { [1] = 5, [2] = 100 };

    [Fact]
    public void Valid_quiz_is_trimmed()
    {
        var quiz = ValidQuiz();
        Assert.Empty(QuizRules.NormalizeAndValidate(quiz, [new(1, 5)], Sizes));
        Assert.Equal("Laser safety", quiz.Name);
        Assert.Null(quiz.Description);
    }

    [Fact]
    public void Quiz_pools_are_checked()
    {
        Assert.Equal([QuizIssueCode.PoolsRequired], Codes(QuizRules.NormalizeAndValidate(ValidQuiz(), [], Sizes)));
        Assert.Equal([QuizIssueCode.PoolTwice], Codes(QuizRules.NormalizeAndValidate(ValidQuiz(), [new(1, 1), new(1, 2)], Sizes)));
        var issues = QuizRules.NormalizeAndValidate(ValidQuiz(), [new(3, 1), new(1, 6), new(1, 0)], Sizes);
        Assert.Equal([QuizIssueCode.PoolTwice, QuizIssueCode.PoolNotFound, QuizIssueCode.CountOutOfRange, QuizIssueCode.CountOutOfRange], Codes(issues));
        Assert.Equal(QuizFields.PoolCount(1), issues[2].Field);
        Assert.Equal([QuizIssueCode.TooManyQuestions], Codes(QuizRules.NormalizeAndValidate(ValidQuiz(), [new(1, 1), new(2, 100)], Sizes)));
    }

    [Fact]
    public void Quiz_settings_are_checked()
    {
        var quiz = new Quiz
        {
            Name = "Laser safety", Description = new string('d', Quiz.DescriptionMaxLength + 1), PassMark = 0, AttemptLimit = 101,
            WaitMinutes = Quiz.MaxWaitMinutes + 1, ValidityMinutes = 0,
        };
        Assert.Equal([QuizIssueCode.DescriptionTooLong, QuizIssueCode.PassMarkOutOfRange, QuizIssueCode.AttemptLimitOutOfRange,
            QuizIssueCode.WaitTimeOutOfRange, QuizIssueCode.ValidityOutOfRange], Codes(QuizRules.NormalizeAndValidate(quiz, [new(1, 1)], Sizes)));
        quiz = new Quiz { Name = "Laser safety", PassMark = 100, AttemptLimit = 100, WaitMinutes = 1, ValidityMinutes = Quiz.MaxValidityMinutes };
        Assert.Empty(QuizRules.NormalizeAndValidate(quiz, [new(1, 1)], Sizes));
    }
}
