using System.Globalization;
using Microsoft.Extensions.Localization;
using Slotter.Backups;
using Slotter.Resources;

namespace Slotter.Components.Pages.Backups;

/// <summary>Localized names and summaries for the backups page.</summary>
public static class BackupText
{
    public static string Section(IStringLocalizer<AppStrings> l, BackupSection section) => l[$"Backups_Section_{section}"];

    public static string Sections(IStringLocalizer<AppStrings> l, IEnumerable<BackupSection> sections) =>
        string.Join(", ", sections.Select(s => Section(l, s)));

    public static string Kind(IStringLocalizer<AppStrings> l, BackupKind kind) => l[$"Backups_Kind_{kind}"];

    public static string Weekday(DayOfWeek day) => CultureInfo.CurrentCulture.DateTimeFormat.GetDayName(day);

    /// <summary>E.g. "Daily at 03:00, keep 14", or "No scheduled backups".</summary>
    public static string Schedule(IStringLocalizer<AppStrings> l, BackupSchedule s)
    {
        var time = s.Time.ToString("HH:mm", CultureInfo.InvariantCulture);
        string when = s.Frequency switch
        {
            BackupFrequency.Off => l["Backups_NoSchedule"],
            BackupFrequency.Hourly => l["Backups_Summary_Hourly", s.IntervalHours],
            BackupFrequency.Daily => l["Backups_Summary_Daily", time],
            _ => l["Backups_Summary_Weekly", Weekday(s.Weekday), time],
        };
        if (s.Frequency == BackupFrequency.Off)
        {
            return when;
        }

        string text = l["Backups_Summary_Keep", when, s.KeepLast];
        return s.MaxAgeDays is { } days ? l["Backups_Summary_MaxAge", text, days] : text;
    }

    /// <summary>Message for a failed operation.</summary>
    public static string Problem(IStringLocalizer<AppStrings> l, BackupProblem problem, string? message, long maxUploadBytes = 0) => problem switch
    {
        BackupProblem.PasswordTooShort => l["Backups_Err_PasswordTooShort", BackupEncryption.MinPasswordLength],
        BackupProblem.NewerFormat => l["Backups_Err_NewerFormat",
            System.Text.RegularExpressions.Regex.Match(message ?? "", @"version (\d+)").Groups[1].Value, BackupFormat.CurrentVersion],
        BackupProblem.TooLarge => l["Backups_Err_TooLarge", maxUploadBytes / 1024 / 1024],
        BackupProblem.Failed or BackupProblem.RecordFailed => l[$"Backups_Err_{problem}", message ?? ""],
        _ => l[$"Backups_Err_{problem}"],
    };

    /// <summary>Local date and time, e.g. "Sunday 1/20/2030 02:00".</summary>
    public static string DateTime(System.DateTime local, bool weekday = false) =>
        (weekday ? local.ToString("dddd ", CultureInfo.CurrentCulture) : "") + local.ToString("d", CultureInfo.CurrentCulture) + " " +
        local.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string Size(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => (bytes / 1024.0).ToString("0.#", CultureInfo.CurrentCulture) + " KB",
        _ => (bytes / 1024.0 / 1024.0).ToString("0.#", CultureInfo.CurrentCulture) + " MB",
    };
}
