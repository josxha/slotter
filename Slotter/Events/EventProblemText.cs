using Microsoft.Extensions.Localization;
using Slotter.Bookings;

namespace Slotter.Events;

/// <summary>
/// Localized text of an <see cref="EventProblem"/>: resx <c>Event_Problem_{Code}</c> with the limit as <c>{0}</c>, prefixed with the
/// resource name if set. Resource problems use <see cref="BookingProblemText"/>.
/// </summary>
public static class EventProblemText
{
    public static string Format(IStringLocalizer localizer, EventProblem problem)
    {
        if (problem.Detail is { } detail)
        {
            return BookingProblemText.Format(localizer, detail);
        }

        var limit = problem.Code switch
        {
            EventProblemCode.NameTooLong => Event.NameMaxLength,
            EventProblemCode.DescriptionTooLong => Event.DescriptionMaxLength,
            EventProblemCode.ReasonTooLong => Event.CancellationReasonMaxLength,
            EventProblemCode.PlacesOutOfRange => Event.MaxPlaces,
            EventProblemCode.DeadlineOutOfRange => EventLead.MaxAmount,
            EventProblemCode.TooManyQuestions => EventQuestion.MaxCount,
            EventProblemCode.QuestionLabelTooLong => EventQuestion.LabelMaxLength,
            EventProblemCode.QuestionMaxLengthOutOfRange => EventQuestion.MaxTextLength,
            _ => problem.Count ?? 0,
        };
        // With one place no minimum fits below the places.
        var key = problem is { Code: EventProblemCode.MinimumOutOfRange, Count: < 1 } ? "Event_Problem_MinimumNeedsPlaces" : $"Event_Problem_{problem.Code}";
        var text = localizer[key, limit].Value;
        return problem.Resource is null ? text : $"{problem.Resource}: {text}";
    }
}
