using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Events;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Required quizzes on the event page and in the event form, arranged by <see cref="QuizData"/>.</summary>
public sealed partial class EventRegistrationUiSteps
{
    private async Task QuizRequiredAsync(string name, string quiz)
    {
        var quizId = await quizzes.QuizAsync(quiz, [("Laser basics", 2)]);
        await EventAsync(name, At("14:00", 1), registration: new EventRegistrationInput(true, RequiredQuizId: quizId));
    }

    [Given(@"^""([^""]+)"" requires the quiz ""([^""]+)"" and ""(\w+)"" holds no valid pass of it$")]
    public async Task QuizNotPassed(string name, string quiz, string userName)
    {
        await QuizRequiredAsync(name, quiz);
        await UserAsync(userName);
    }

    [Given(@"^""([^""]+)"" requires the quiz ""([^""]+)"" and ""(\w+)"" passed it$")]
    public async Task QuizPassed(string name, string quiz, string userName)
    {
        await QuizRequiredAsync(name, quiz);
        await UserAsync(userName);
        await quizzes.TakeAsync(userName, quiz, 2);
    }

    [When(@"^""(\w+)"" opens the event page of ""([^""]+)""$")]
    public Task OpensEventPageOf(string userName, string name) => OpensTheEventPage(userName);

    [Then(@"^""Take quiz"" is shown instead of ""Register""$")]
    public async Task TakeQuizShown()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("take-quiz")).ToHaveTextAsync(driver.Text("Quiz_Take"));
        await Expect(page.GetByTestId("register")).ToHaveCountAsync(0);
    }

    [Then(@"^""Register"" is shown$")]
    public async Task RegisterShown()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("register")).ToHaveTextAsync(driver.Text("Registration_Register"));
        await Expect(page.GetByTestId("take-quiz")).ToHaveCountAsync(0);
    }

    [Then(@"^""([^""]+)"" is shown as passed$")]
    public async Task QuizShownPassed(string quiz) =>
        await Expect((await driver.PageAsync()).GetByTestId("required-quiz")).ToHaveTextAsync($"{quiz}: {driver.Text("Quiz_State_Passed")}");

    [Given(@"^the quiz ""([^""]+)""$")]
    public Task WithQuiz(string quiz) => quizzes.QuizAsync(quiz);

    [When(@"^the user selects ""([^""]+)"", chooses the required quiz ""([^""]+)"" and saves$")]
    public async Task ChoosesQuiz(string option, string quiz)
    {
        await SelectsRegistration(option);
        var page = await driver.PageAsync();
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Event_Field_Name")), "Laser cutter introduction");
        await driver.SetDateTimeAsync(page, "Blocked_StartDate", "Blocked_StartTime", At("14:00", 4));
        var field = page.GetByTestId("required-quiz");
        await field.FillAsync(quiz[..5]);
        await page.GetByRole(AriaRole.Option, new() { Name = quiz, Exact = true }).ClickAsync();
        await Expect(field).ToHaveValueAsync(quiz);
        await page.GetByTestId("save").ClickAsync();
        await Expect(page.GetByText(driver.Text("Event_Saved"), new() { Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^the event page names the quiz ""([^""]+)""$")]
    public async Task PageNamesQuiz(string quiz)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/events/\d+$"));
        await Expect(page.GetByTestId("required-quiz").GetByRole(AriaRole.Link)).ToHaveTextAsync(quiz);
    }
}
