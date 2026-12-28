using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Events;
using Slotter.Quizzes;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Quiz pages in the browser. Pools, quizzes and attempts are arranged by <see cref="QuizData"/>; generated questions have the options
/// "Right" and "Wrong". "The user" who manages quizzes holds "Manage quizzes".
/// </summary>
[Binding]
[Scope(Feature = "quiz-ui")]
[Scope(Feature = "quiz-management-ui")]
public sealed class QuizUiSteps(SlotterDriver driver, NavigationSteps navigation, QuizData quizzes)
{
    private const string Quiz = "Laser safety";
    private const string User = "jdoe";

    private int? _attempt;

    private string QuizPath(string name) => "/quizzes/" + quizzes.Quiz(name).ToString(CultureInfo.InvariantCulture);

    private string AttemptPath(int attempt, int? eventId = null) =>
        $"{QuizPath(Quiz)}/attempts/{attempt.ToString(CultureInfo.InvariantCulture)}" + (eventId is { } e ? $"?event={e}" : "");

    private async Task<IPage> OpenAsync(string userName, string path)
    {
        await navigation.UserOpens(userName, path);
        return await driver.PageAsync();
    }

    private async Task<IPage> AsManagerAsync(string path)
    {
        await driver.EnsureUserAsync(AccountSteps.DefaultUser, Permissions.ManageQuizzes);
        return await OpenAsync(AccountSteps.DefaultUser, path);
    }

    private static ILocator Questions(IPage page) => page.GetByTestId("question");

    /// <summary>Clicks the option <paramref name="text"/> of question <paramref name="index"/> and waits until the server has it.</summary>
    private async Task AnswerAsync(IPage page, int index, string text)
    {
        var radio = Questions(page).Nth(index).GetByRole(AriaRole.Radio, new() { Name = text, Exact = true });
        await radio.CheckAsync();
        await Expect(radio).ToBeCheckedAsync();
        var attempt = _attempt!.Value;
        for (var i = 0; i < 50; i++)
        {
            if ((await quizzes.AttemptAsync(User, attempt)).Questions[index].Answer is not null)
            {
                return;
            }

            await Task.Delay(100);
        }

        Assert.Fail($"Answer to question {index + 1} not saved.");
    }

    private async Task SubmitAsync(IPage page)
    {
        await page.GetByTestId("submit-quiz").ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = driver.Text("Quiz_Submit"), Exact = true }).ClickAsync();
        await Expect(page.GetByTestId("attempt-result")).ToBeVisibleAsync();
    }

    // --- Quiz list ---

    [Given(@"^a user who holds every permission but not ""([^""]+)"" and not ""([^""]+)""$")]
    public Task AllBut(string first, string second)
    {
        var excluded = new[] { first, second }.Select(name => Permissions.All.Single(p => driver.Text($"Permission_{p}") == name)).ToList();
        return driver.CreateUserAsync(AccountSteps.DefaultUser, [.. Permissions.All.Except(excluded)]);
    }

    [Then(@"^the quiz list is shown$")]
    public async Task ListShown()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/quizzes$"));
        await Expect(page.GetByText(driver.Text("Quiz_List_Help"))).ToBeVisibleAsync();
    }

    [Given(@"^quizzes ""([^""]+)"" and ""([^""]+)""$")]
    public async Task TwoQuizzes(string first, string second)
    {
        await quizzes.QuizAsync(first);
        await quizzes.QuizAsync(second);
    }

    [Then(@"^""([^""]+)"" is listed first$")]
    public async Task ListedFirst(string name) =>
        await Expect((await driver.PageAsync()).GetByTestId("quizzes").Locator("tbody tr").First.Locator("td").First).ToHaveTextAsync(name);

    [Then(@"^no ""New quiz"" and no ""Question pools"" is shown$")]
    public async Task NoManageButtons()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Quiz_List_Help"))).ToBeVisibleAsync();
        await Expect(page.GetByTestId("new-quiz")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("question-pools")).ToHaveCountAsync(0);
    }

    // --- Quiz form ---

    [Given(@"^the pool ""([^""]+)"" with (\d+) questions$")]
    public Task PoolWithQuestions(string name, int count) => quizzes.PoolAsync(name, count);

    [When(@"^the user enters ""([^""]+)"", adds ""([^""]+)"" with (\d+) questions, pass mark (\d+), attempt limit (\d+), wait time 1 hour and saves$")]
    public async Task EntersQuiz(string name, string pool, int count, int passMark, int limit)
    {
        var page = await AsManagerAsync("/quizzes/new");
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Quiz_Field_Name")), name);
        var row = page.GetByTestId("pool-row");
        // The form preselects the only pool.
        await Expect(row.GetByRole(AriaRole.Combobox, new() { Name = driver.Text("Quiz_Field_Pool") })).ToHaveValueAsync(new Regex($"^{Regex.Escape(pool)} "));
        await SlotterDriver.FillAsync(row.GetByLabel(driver.Text("Quiz_Field_QuestionCount")), count.ToString(CultureInfo.InvariantCulture));
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Quiz_Field_PassMark")), passMark.ToString(CultureInfo.InvariantCulture));
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Quiz_Field_AttemptLimit")), limit.ToString(CultureInfo.InvariantCulture));
        var wait = page.GetByTestId("wait-time");
        await SlotterDriver.FillAsync(wait.GetByLabel(driver.Text("Quiz_Field_WaitTime")), "1");
        var unit = wait.GetByRole(AriaRole.Combobox, new() { Name = driver.Text("Field_Unit"), Exact = true });
        await unit.ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = driver.Text("TimeUnit_Hours"), Exact = true }).ClickAsync();
        await Expect(unit).ToHaveValueAsync(driver.Text("TimeUnit_Hours"));
        await page.GetByTestId("save").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/quizzes$"));
    }

    [Then(@"^the quiz list shows ""([^""]+)"" with (\d+) questions and pass mark (\d+) %$")]
    public async Task ListShows(string name, int questions, int passMark)
    {
        var row = (await driver.PageAsync()).GetByTestId("quizzes").Locator("tbody tr").Filter(new() { HasText = name });
        await Expect(row.Locator("td").Nth(1)).ToHaveTextAsync(questions.ToString(CultureInfo.InvariantCulture));
        await Expect(row.Locator("td").Nth(2)).ToHaveTextAsync($"{passMark} %");
    }

    // --- Pools ---

    [Given(@"^the quiz ""([^""]+)"" draws from the pool ""([^""]+)""$")]
    public Task QuizDrawsFrom(string name, string pool) => quizzes.QuizAsync(name, [(pool, 2)]);

    [Then(@"^""([^""]+)"" is listed with ""([^""]+)""$")]
    public async Task PoolListedWith(string pool, string quiz)
    {
        var row = (await driver.PageAsync()).GetByTestId("pools").Locator("tbody tr").Filter(new() { HasText = pool });
        await Expect(row).ToContainTextAsync(quiz);
    }

    [Given(@"^the pool ""([^""]+)"" with the single choice question ""([^""]+)""$")]
    public Task PoolWithQuestion(string pool, string text) =>
        quizzes.QuestionAsync(pool, QuizData.SingleChoice(text, "PVC", "Plywood", "Acrylic"));

    [When(@"^an authorized user opens the pool ""([^""]+)""$")]
    public Task OpensPool(string pool) => navigation.AuthorizedUserOpens($"/quizzes/pools/{quizzes.Pool(pool).ToString(CultureInfo.InvariantCulture)}");

    [Then(@"^""([^""]+)"" is listed as single choice$")]
    public async Task ListedAsSingleChoice(string text)
    {
        var row = (await driver.PageAsync()).GetByTestId("questions").Locator("tbody tr").Filter(new() { HasText = text });
        await Expect(row).ToContainTextAsync(driver.Text("Quiz_Type_SingleChoice"));
    }

    [When(@"^the user enters ""([^""]+)"", chooses single choice, adds the options ""([^""]+)"", ""([^""]+)"" and ""([^""]+)"", marks ""([^""]+)"" as correct and saves$")]
    public async Task AddsQuestion(string text, string first, string second, string third, string correct)
    {
        var pool = await quizzes.PoolAsync("Laser basics");
        var page = await AsManagerAsync($"/quizzes/pools/{pool.ToString(CultureInfo.InvariantCulture)}/questions/new");
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Quiz_Field_Text")), text);
        await page.GetByTestId("question-type").GetByRole(AriaRole.Radio, new() { Name = driver.Text("Quiz_Type_SingleChoice"), Exact = true }).CheckAsync();
        await page.GetByTestId("add-part").ClickAsync();
        string[] options = [first, second, third];
        var rows = page.GetByTestId("part-row");
        await Expect(rows).ToHaveCountAsync(3);
        for (var i = 0; i < options.Length; i++)
        {
            await SlotterDriver.FillAsync(rows.Nth(i).GetByLabel(driver.Text("Quiz_Option", i + 1)), options[i]);
        }

        await rows.Nth(Array.IndexOf(options, correct)).GetByRole(AriaRole.Checkbox).CheckAsync();
        await page.GetByTestId("save").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"/quizzes/pools/{pool}$"));
    }

    [Then(@"^the pool lists ""([^""]+)""$")]
    public async Task PoolLists(string text) =>
        await Expect((await driver.PageAsync()).GetByTestId("questions")).ToContainTextAsync(text);

    // --- Results ---

    [Given(@"^""(\w+)"" failed an attempt of ""([^""]+)""$")]
    public async Task FailedAttempt(string userName, string name)
    {
        await quizzes.QuizAsync(name);
        await quizzes.TakeAsync(userName, name, 0);
    }

    [When(@"^a user who holds ""View quiz results"" opens the results of ""([^""]+)"" and deletes the attempt of ""(\w+)""$")]
    public async Task DeletesAttempt(string name, string userName)
    {
        await driver.EnsureUserAsync("assistant", Permissions.ViewQuizResults);
        var page = await OpenAsync("assistant", $"{QuizPath(name)}/results");
        var row = page.GetByTestId("results").Locator("tbody tr").Filter(new() { HasText = userName });
        await row.GetByTestId("delete-attempt").ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Delete"), Exact = true }).ClickAsync();
        await Expect(page.GetByText(driver.Text("Quiz_Attempt_Deleted"))).ToBeVisibleAsync();
    }

    [Then(@"^the results of ""([^""]+)"" list no attempt of ""(\w+)""$")]
    public async Task NoAttemptListed(string name, string userName)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Quiz_Results_Empty"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText(userName)).ToHaveCountAsync(0);
    }

    // --- Quiz page ---

    [Given(@"^the quiz ""([^""]+)"" allows (\d+) attempts and ""(\w+)"" failed (\d+) attempts$")]
    public async Task LimitAndFailed(string name, int limit, string userName, int failed)
    {
        await quizzes.QuizAsync(name, [("Laser basics", 2)], attemptLimit: limit);
        for (var i = 0; i < failed; i++)
        {
            await quizzes.TakeAsync(userName, name, 0);
        }
    }

    [When(@"^""(\w+)"" opens the quiz page of ""([^""]+)""$")]
    public async Task OpensQuizPage(string userName, string name)
    {
        await quizzes.QuizAsync(name);
        await OpenAsync(userName, QuizPath(name));
    }

    [Then(@"^the attempts show ""([^""]+)"" and ""Start quiz"" is not offered$")]
    public async Task AttemptCount(string count)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("attempt-count")).ToHaveTextAsync(count);
        await Expect(page.GetByTestId("start-quiz")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("start-problem")).ToHaveCountAsync(0);
    }

    [Then(@"^the attempts of ""\w+"" are listed as ""([^""]+)"", ""([^""]+)"" and ""([^""]+)""$")]
    public async Task AttemptsListed(string first, string second, string third)
    {
        var numbers = (await driver.PageAsync()).GetByTestId("attempt-number");
        var expected = new[] { third, second, first }.Select(n => n.Replace(driver.Text("Quiz_Field_Attempt") + " ", "")).ToArray();
        await Expect(numbers).ToHaveTextAsync(expected);
    }

    [When(@"^a visitor who is not signed in opens the quiz page of ""([^""]+)""$")]
    public async Task VisitorOpens(string name)
    {
        await quizzes.QuizAsync(name);
        await driver.GotoAsync(QuizPath(name));
    }

    [Given(@"^""(\w+)"" answered (\d+) of (\d+) questions of an attempt$")]
    public async Task AnsweredSome(string userName, int answered, int total)
    {
        await quizzes.QuizAsync(Quiz, [("Laser basics", total)]);
        _attempt = await quizzes.StartAsync(userName, Quiz);
        var page = await OpenAsync(userName, AttemptPath(_attempt.Value));
        await Expect(Questions(page)).ToHaveCountAsync(total);
        for (var i = 0; i < answered; i++)
        {
            await AnswerAsync(page, i, QuizData.Right);
        }
    }

    [When(@"^""(\w+)"" selects ""Submit""$")]
    public async Task SelectsSubmit(string userName) => await (await driver.PageAsync()).GetByTestId("submit-quiz").ClickAsync();

    [Then(@"^the confirmation names the unanswered question$")]
    public async Task ConfirmationNamesUnanswered() =>
        await Expect((await driver.PageAsync()).GetByRole(AriaRole.Dialog)).ToContainTextAsync(driver.Text("Quiz_Submit_ConfirmUnanswered", "8"));

    [Given(@"^""(\w+)"" answered the first question of an attempt$")]
    public Task AnsweredFirst(string userName) => AnsweredSome(userName, 1, 3);

    [When(@"^""(\w+)"" reloads the page and continues the quiz$")]
    public async Task ReloadsAndContinues(string userName)
    {
        var page = await OpenAsync(userName, QuizPath(Quiz));
        await page.GetByTestId("start-quiz").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"/attempts/{_attempt}$"));
        await Expect(Questions(page)).ToHaveCountAsync(3);
    }

    [Then(@"^the first question shows the answer of ""(\w+)""$")]
    public async Task FirstQuestionShowsAnswer(string userName)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("start-quiz")).ToHaveCountAsync(0);
        await Expect(Questions(page).Nth(0).GetByRole(AriaRole.Radio, new() { Name = QuizData.Right, Exact = true })).ToBeCheckedAsync();
        await Expect(Questions(page).Nth(1).GetByRole(AriaRole.Radio, new() { Name = QuizData.Right, Exact = true })).Not.ToBeCheckedAsync();
    }

    [Given(@"^""(\w+)"" opened the quiz ""([^""]+)"" from the event ""([^""]+)""$")]
    public async Task OpenedFromEvent(string userName, string name, string ev)
    {
        var quiz = await quizzes.QuizAsync(name, [("Laser basics", 2)]);
        var eventId = await driver.CreateEventAsync(new EventInput(ev, null, driver.Day(1, 14), driver.Day(1, 16), 8, null, await driver.AdminIdAsync(), [],
            new EventRegistrationInput(true, RequiredQuizId: quiz)));
        var page = await OpenAsync(userName, $"/events/{eventId.ToString(CultureInfo.InvariantCulture)}");
        await page.GetByTestId("take-quiz").ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex($@"{QuizPath(name)}\?event={eventId}$"));
        await page.GetByTestId("start-quiz").ClickAsync();
        await Expect(Questions(page)).ToHaveCountAsync(2);
        _attempt = int.Parse(Regex.Match(page.Url, @"/attempts/(\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
    }

    [When(@"^""(\w+)"" submits an attempt with enough correct answers$")]
    public async Task SubmitsEnough(string userName)
    {
        var page = await driver.PageAsync();
        for (var i = 0; i < 2; i++)
        {
            await AnswerAsync(page, i, QuizData.Right);
        }

        await SubmitAsync(page);
    }

    [Then(@"^""Passed"" is shown with a link back to ""([^""]+)""$")]
    public async Task PassedWithLinkBack(string ev)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("attempt-result")).ToContainTextAsync(driver.Text("Quiz_Passed"));
        var back = page.GetByTestId("back-to-event");
        await Expect(back).ToHaveTextAsync(driver.Text("Quiz_BackToEvent", ev));
        await back.ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/events/\d+$"));
        await Expect(page.GetByTestId("required-quiz")).ToContainTextAsync(driver.Text("Quiz_State_Passed"));
    }
}
