using System.Globalization;

namespace Daycord.Desktop.ViewModels;

internal static class TaskTimeDateInput
{
    private static readonly string[] Formats =
    [
        "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd", "yyyy/MM/dd",
        "MM/dd/yyyy", "M/d/yyyy", "dd/MM/yyyy", "d/M/yyyy",
        "MM.dd.yyyy", "M.d.yyyy"
    ];

    public static bool TryParse(string? text, CultureInfo culture, out DateOnly date)
    {
        date = default;
        return !string.IsNullOrWhiteSpace(text) &&
               (DateOnly.TryParseExact(text, Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date) ||
                DateOnly.TryParse(text, culture, DateTimeStyles.None, out date));
    }

    public static string Format(DateOnly date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
