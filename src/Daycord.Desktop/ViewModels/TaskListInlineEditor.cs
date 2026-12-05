using CommunityToolkit.Mvvm.ComponentModel;

namespace Daycord.Desktop.ViewModels;

internal enum TaskInlineField { Status, Planned, Actual }

internal sealed record TaskInlineRecord(
    Guid Id, DateOnly Date, int Minutes, string? Description = null, string? Note = null);

internal sealed partial class TaskListInlineEditor(
    TaskListRowViewModel row, TaskInlineField field) : ObservableObject
{
    public TaskListRowViewModel Row { get; } = row;
    public TaskInlineField Field { get; } = field;
    public IReadOnlyList<TaskInlineRecord> Records { get; private set; } = [];
    public TaskInlineRecord? Record { get; private set; }
    public bool IsForm { get; private set; }
    public bool IsNew => IsForm && Record is null;
    public bool IsLoading { get; set; }
    public bool IsSaving { get; set; }
    public string? ErrorKey { get; set; }
    public Action? PendingAction { get; set; }
    public int MinutesPerDay { get; private set; }

    [ObservableProperty] private string _dateInput = string.Empty;
    [ObservableProperty] private string _durationInput = string.Empty;
    [ObservableProperty] private string _descriptionInput = string.Empty;
    [ObservableProperty] private string _noteInput = string.Empty;

    private (string Date, string Duration, string Description, string Note) _baseline;
    private (string, string, string, string) Snapshot =>
        (DateInput, DurationInput, DescriptionInput, NoteInput);
    public bool IsDirty => IsForm && Snapshot != _baseline;

    public void Initialize(IReadOnlyList<TaskInlineRecord> records, int minutesPerDay)
    {
        Records = records;
        if (records.Count <= 1)
            OpenForm(records.FirstOrDefault(), minutesPerDay);
    }

    public void OpenForm(TaskInlineRecord? record, int minutesPerDay)
    {
        Record = record;
        MinutesPerDay = minutesPerDay;
        var defaultDate = Field == TaskInlineField.Planned
            ? Row.TaskDate ?? DateOnly.FromDateTime(DateTime.Today)
            : DateOnly.FromDateTime(DateTime.Today);
        DateInput = TaskTimeDateInput.Format(record?.Date ?? defaultDate);
        DurationInput = record is null ? string.Empty : PlannedDuration.Format(record.Minutes);
        DescriptionInput = record?.Description ?? string.Empty;
        NoteInput = record?.Note ?? string.Empty;
        _baseline = Snapshot;
        ErrorKey = null;
        IsForm = true;
    }

    public void ShowRecords()
    {
        Record = null;
        ErrorKey = null;
        IsForm = false;
    }
}
