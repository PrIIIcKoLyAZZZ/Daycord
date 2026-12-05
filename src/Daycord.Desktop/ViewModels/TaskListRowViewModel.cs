using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Daycord.Core.Application.Models;
using Daycord.Core.Domain.Entities;
using Daycord.Desktop.Localization;

namespace Daycord.Desktop.ViewModels;

public sealed class TaskListRowViewModel : ObservableObject
{
    private TaskListItem _task;
    private readonly ILocalizationService _localization;

    public TaskListRowViewModel(
        TaskListItem task,
        ILocalizationService localization)
    {
        _task = task
            ?? throw new ArgumentNullException(nameof(task));

        _localization = localization
            ?? throw new ArgumentNullException(nameof(localization));
    }

    public Guid Id => _task.Id;
    internal Guid StatusId => _task.StatusId;

    public string EditPlannedLabel => ActionLabel("TaskInlinePlan", PlannedText);
    public string EditActualLabel => ActionLabel("TaskInlineActual", ActualText);
    public string EditStatusLabel => ActionLabel("TaskListColumnStatus", StatusText);

    private string ActionLabel(string key, string value) =>
        $"{_localization.GetString(key)} · {value} · {Title}";

    internal void UpdateStatus(TaskStatusDefinition status)
    {
        _task.StatusId = status.Id;
        _task.StatusName = status.Name;
        _task.StatusSystemKey = status.IsSystem ? status.SystemKey : null;
        _task.IsCompleted = status.IsCompleted;
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(IsCompleted));
        OnPropertyChanged(nameof(EditStatusLabel));
    }

    internal void UpdateTime(TaskInlineField field, long? minutes)
    {
        if (field == TaskInlineField.Planned)
        {
            _task.TotalPlannedMinutes = minutes;
            OnPropertyChanged(nameof(PlannedText));
            OnPropertyChanged(nameof(EditPlannedLabel));
        }
        else
        {
            _task.TotalActualMinutes = minutes;
            OnPropertyChanged(nameof(ActualText));
            OnPropertyChanged(nameof(EditActualLabel));
        }
    }

    // Used to retain only date-matching rows during Home -> Tasks.
    // Planned and actual work dates must not affect this filter.
    internal DateOnly? TaskDate => _task.TaskDate;

    public string Title => _task.Title;

    public string TaskNumberText =>
        _task.TaskNumber ?? string.Empty;

    public bool HasTaskNumber =>
        !string.IsNullOrWhiteSpace(_task.TaskNumber);

    public string ShortDescriptionText =>
        string.IsNullOrWhiteSpace(_task.ShortDescription)
            ? "—"
            : _task.ShortDescription;

    public string DateText =>
        _task.TaskDate is DateOnly date
            ? date.ToString(
                "d",
                CultureInfo.GetCultureInfo(
                    _localization.CurrentLanguage))
            : "—";

    public string PlannedText =>
        FormatDuration(_task.TotalPlannedMinutes);

    public string ActualText =>
        FormatDuration(_task.TotalActualMinutes);

    public string StatusText =>
        _task.StatusSystemKey switch
        {
            "open" =>
                _localization.GetString("TaskListStatusOpen"),

            "completed" =>
                _localization.GetString("TaskListStatusCompleted"),

            _ => _task.StatusName
        };

    public bool IsCompleted => _task.IsCompleted;

    // Reuse the already localized "Open task" resource from Calendar.
    public string OpenTaskLabel =>
        _localization.GetString("CalendarOpenTask");

    /// <summary>
    /// Update an existing visual row without changing its identity.
    /// // Each property notifies the UI only when its source value changed.
    /// </summary>
    /// <param name="task"></param>
    /// <exception cref="ArgumentNullException"></exception>
    /// <exception cref="ArgumentException"></exception>
    public void Update(TaskListItem task)
    {
        ArgumentNullException.ThrowIfNull(task);

        if (task.Id != Id)
        {
            throw new ArgumentException(
                "A row cannot be updated with a different task ID.",
                nameof(task));
        }

        var previous = _task;
        _task = task;

        if (previous.Title != task.Title)
        {
            OnPropertyChanged(nameof(Title));
            NotifyActionLabels();
        }

        if (previous.TaskNumber != task.TaskNumber)
        {
            OnPropertyChanged(nameof(TaskNumberText));
            OnPropertyChanged(nameof(HasTaskNumber));
        }

        if (previous.ShortDescription != task.ShortDescription)
        {
            OnPropertyChanged(nameof(ShortDescriptionText));
        }

        if (previous.TaskDate != task.TaskDate)
        {
            OnPropertyChanged(nameof(DateText));
        }

        if (previous.TotalPlannedMinutes != task.TotalPlannedMinutes)
        {
            OnPropertyChanged(nameof(PlannedText));
            OnPropertyChanged(nameof(EditPlannedLabel));
        }

        if (previous.TotalActualMinutes != task.TotalActualMinutes)
        {
            OnPropertyChanged(nameof(ActualText));
            OnPropertyChanged(nameof(EditActualLabel));
        }

        if (previous.StatusId != task.StatusId ||
            previous.StatusName != task.StatusName ||
            previous.StatusSystemKey != task.StatusSystemKey)
        {
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(EditStatusLabel));
        }

        if (previous.IsCompleted != task.IsCompleted)
        {
            OnPropertyChanged(nameof(IsCompleted));
        }
    }

    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(DateText));
        OnPropertyChanged(nameof(PlannedText));
        OnPropertyChanged(nameof(ActualText));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(OpenTaskLabel));
        NotifyActionLabels();
    }

    private void NotifyActionLabels()
    {
        OnPropertyChanged(nameof(EditPlannedLabel));
        OnPropertyChanged(nameof(EditActualLabel));
        OnPropertyChanged(nameof(EditStatusLabel));
    }

    internal string FormatDuration(long? totalMinutes)
    {
        if (!totalMinutes.HasValue)
        {
            return "—";
        }

        var hours = totalMinutes.Value / 60;
        var minutes = totalMinutes.Value % 60;

        var hourUnit = _localization.GetString(
            "TaskListHoursUnit");

        var minuteUnit = _localization.GetString(
            "TaskListMinutesUnit");

        if (hours == 0)
        {
            return $"{minutes}{minuteUnit}";
        }

        if (minutes == 0)
        {
            return $"{hours}{hourUnit}";
        }

        return $"{hours}{hourUnit} {minutes}{minuteUnit}";
    }
}