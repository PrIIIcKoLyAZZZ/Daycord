using System.Globalization;
using Daycord.Desktop.Localization;

namespace Daycord.Desktop.ViewModels;

internal sealed class TaskCreationDates
{
    // Insertion order also records the most recently selected surviving date.
    private List<DateOnly>? _dates;

    public int Count => _dates?.Count ?? 0;
    public bool IsExplicitlyEmpty => _dates is { Count: 0 };
    public DateOnly? LastSelected => _dates is { Count: > 0 } ? _dates[^1] : null;
    public IReadOnlyList<DateOnly>? Snapshot() => _dates?.ToArray();

    public IReadOnlyList<DateOnly> ForCalendar(DateOnly? singleDate) =>
        Snapshot() ?? (singleDate is { } date && date != default ? [date] : []);

    public void Toggle(DateOnly date, DateOnly? singleDate)
    {
        if (date == default)
            return;

        _dates ??= [.. ForCalendar(singleDate)];
        if (!_dates.Remove(date))
            _dates.Add(date);
    }

    public void Reset() => _dates = null;

    public static string Format(
        ILocalizationService localization,
        CultureInfo culture,
        string resource,
        int count)
    {
        var suffix = culture.TwoLetterISOLanguageName == "ru"
            ? (count % 100, count % 10) switch
            {
                (>= 11 and <= 14, _) => "Many",
                (_, 1) => "One",
                (_, >= 2 and <= 4) => "Few",
                _ => "Many"
            }
            : count == 1 ? "One" : "Many";

        return string.Format(culture, localization.GetString(resource + suffix), count);
    }
}
