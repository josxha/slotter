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
        var text = localizer[$"Event_Problem_{problem.Code}", limit].Value;
        return problem.Resource is null ? text : $"{problem.Resource}: {text}";
    }
}
