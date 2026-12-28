using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Events;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>Required quizzes of events, arranged by <see cref="QuizData"/>; a pass is valid for one hour.</summary>
public sealed partial class EventRegistrationSteps
{
    private async Task<int> QuizRequiredAsync(string name, string quiz)
    {
        var quizId = await quizzes.QuizAsync(quiz, [("Laser basics", 2)], validityMinutes: 60);
        return await EventAsync(await InputAsync(name, registration: new EventRegistrationInput(true, RequiredQuizId: quizId)));
    }

    [When(@"^an authorized user saves ""([^""]+)"" with registration on and required quiz ""([^""]+)""$")]
    public async Task SavesWithQuiz(string name, string quiz)
    {
        var quizId = await quizzes.QuizAsync(quiz);
        var result = await SaveAsync(null, null, await InputAsync(name, registration: new EventRegistrationInput(true, RequiredQuizId: quizId)));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    [Then(@"^the event requires the quiz ""([^""]+)""$")]
    public async Task RequiresQuiz(string quiz)
    {
        var ev = (await driver.WithAsync<EventService, EventSummary?>(async s => await s.GetAsync(await driver.AdministratorAsync(), _event!.Value)))!;
        Assert.Equal(quizzes.Quiz(quiz), ev.RequiredQuizId);
    }

    [Given(@"^""([^""]+)"" requires the quiz ""([^""]+)"" and ""(\w+)"" holds no valid pass of it$")]
    public async Task QuizNotPassed(string name, string quiz, string userName)
    {
        await QuizRequiredAsync(name, quiz);
        await quizzes.TakeAsync(userName, quiz, 0);
    }

    [Given(@"^""([^""]+)"" requires the quiz ""([^""]+)"" and ""(\w+)"" passed it$")]
    public async Task QuizPassed(string name, string quiz, string userName)
    {
        await QuizRequiredAsync(name, quiz);
        await quizzes.TakeAsync(userName, quiz, 2);
    }

    [Given(@"^""(\w+)"" registered for ""([^""]+)"" with a valid pass of ""([^""]+)""$")]
    public async Task RegisteredWithPass(string userName, string name, string quiz)
    {
        await QuizPassed(name, quiz, userName);
        await RegisteredAsync(userName);
    }

    [When(@"^the pass of ""(\w+)"" expires before the event$")]
    public async Task PassExpires(string userName)
    {
        driver.Server.SetLocal(driver.Day(0, 10, 30));
        var page = (await driver.WithAsync<EventRegistrationService, EventPageInfo?>(s => s.GetPageAsync(driver.Principal(userName), _event!.Value)))!;
        Assert.Null(page.RequiredQuiz!.Pass);
        Assert.False(page.HasStarted);
    }

    [Then(@"^""(\w+)"" stays registered$")]
    public async Task StaysRegistered(string userName)
    {
        var participant = await ParticipantAsync(userName);
        Assert.Equal(EventRegistrationStatus.Registered, participant.Status);
    }
}
