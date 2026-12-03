namespace Daycord.Core.Application.Models;

/// <summary>
/// Stable duration format identifiers for Excel report presets.
/// Do not renumber: these values are persisted in SQLite.
/// </summary>
public enum WorkReportDurationFormat
{
    HoursAndMinutes = 0,
    DecimalHours = 1,
    TextDuration = 2
}
