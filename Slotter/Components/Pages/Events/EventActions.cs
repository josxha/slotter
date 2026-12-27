using Slotter.Localization;
using System.Security.Claims;
using Microsoft.Extensions.Localization;
using MudBlazor;
using Slotter.BlockedTimes;
using Slotter.Components.Shared;
using Slotter.Events;
using Slotter.Resources;

namespace Slotter.Components.Pages.Events;

/// <summary>Cancel and delete with their dialogs; shared by the event list and form. Results go to the page area.</summary>
public sealed class EventActions(EventService service, IDialogService dialogs, StatusMessages status, IStringLocalizer<AppStrings> localizer)
{
    /// <summary>Asks for the reason and cancels; true if cancelled.</summary>
    public async Task<bool> CancelAsync(ClaimsPrincipal user, EventSummary ev)
    {
        var parameters = new DialogParameters<CancelEventDialog> { { d => d.Name, ev.LocalName() }, { d => d.Registered, ev.Registered } };
        var dialog = await dialogs.ShowAsync<CancelEventDialog>(localizer["Event_Cancel_Title"], parameters,
            new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true });
        if (await dialog.Result is not { Canceled: false, Data: string reason })
        {
            return false;
        }

        return Report(await service.CancelAsync(user, ev.Id, ev.ChangedAt, reason), localizer["Event_Cancelled"]);
    }

    /// <summary>
    /// Asks for confirmation and deletes; true if deleted. With <paramref name="leavesPage"/> the caller navigates away after a
    /// deletion, so the success message is kept for the next page.
    /// </summary>
    public async Task<bool> DeleteAsync(ClaimsPrincipal user, EventSummary ev, bool leavesPage = false)
    {
        var confirmed = await dialogs.ShowMessageBoxAsync(localizer["Event_Delete_Title"],
            localizer["Event_Delete_Confirm", ev.LocalName(), BlockedTimeFormat.Period(ev.Start, ev.End, localizer)],
            yesText: localizer["Res_Delete"], cancelText: localizer["Res_Cancel"]);
        return confirmed == true && Report(await service.DeleteAsync(user, ev.Id), localizer["Event_Deleted"], leavesPage);
    }

    private bool Report(EventResult result, string success, bool nextPage = false)
    {
        if (!result.Succeeded)
        {
            status.Show(StatusMessages.PageArea, result.Problems.Select(p => StatusMessage.Error(EventProblemText.Format(localizer, p))));
            return false;
        }

        if (nextPage)
        {
            status.ShowOnNextPage(StatusMessage.Success(success));
        }
        else
        {
            status.Show(StatusMessages.PageArea, StatusMessage.Success(success));
        }

        return true;
    }
}
