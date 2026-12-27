using Slotter.Localization;
using System.Security.Claims;
using Microsoft.Extensions.Localization;
using MudBlazor;
using Slotter.BlockedTimes;
using Slotter.Events;
using Slotter.Resources;

namespace Slotter.Components.Pages.Events;

/// <summary>Cancel and delete with their dialogs; shared by the event list and form.</summary>
public sealed class EventActions(EventService service, IDialogService dialogs, ISnackbar snackbar, IStringLocalizer<AppStrings> localizer)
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

    /// <summary>Asks for confirmation and deletes; true if deleted.</summary>
    public async Task<bool> DeleteAsync(ClaimsPrincipal user, EventSummary ev)
    {
        var confirmed = await dialogs.ShowMessageBoxAsync(localizer["Event_Delete_Title"],
            localizer["Event_Delete_Confirm", ev.LocalName(), BlockedTimeFormat.Period(ev.Start, ev.End, localizer)],
            yesText: localizer["Res_Delete"], cancelText: localizer["Res_Cancel"]);
        return confirmed == true && Report(await service.DeleteAsync(user, ev.Id), localizer["Event_Deleted"]);
    }

    private bool Report(EventResult result, string success)
    {
        if (result.Succeeded)
        {
            snackbar.Add(success, Severity.Success);
            return true;
        }

        foreach (var problem in result.Problems)
        {
            snackbar.Add(EventProblemText.Format(localizer, problem), Severity.Error);
        }

        return false;
    }
}
