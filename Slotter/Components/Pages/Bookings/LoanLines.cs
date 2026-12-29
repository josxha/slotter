namespace Slotter.Components.Pages.Bookings;

/// <summary>Devices of a loan entered as one line per device.</summary>
public static class LoanLines
{
    public static List<string> Split(string? text) =>
        (text ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
}
