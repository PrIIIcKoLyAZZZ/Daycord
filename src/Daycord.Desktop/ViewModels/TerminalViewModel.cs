using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Daycord.Core.Application.Models;
using Daycord.Core.Application.Services;
using Daycord.Core.Domain.Entities;
using Daycord.Desktop.Localization;
using Daycord.Desktop.Navigation;
using Daycord.Desktop.Settings;

namespace Daycord.Desktop.ViewModels;

public sealed partial class TerminalViewModel : ObservableObject, IDisposable
{
    private static readonly string[] DateFormats =
    [
        "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd", "yyyy/MM/dd",
        "MM/dd/yyyy", "M/d/yyyy"
    ];

    private readonly TaskService _taskService;
    private readonly ILocalizationService _localization;
    private readonly INavigationService _navigation;
    private readonly IAppSettingsService _appSettings;
    private readonly CancellationTokenSource _sessionCancellation = new();

    private readonly TaskCreationDates _creationDates = new();
    private bool _updatingCalendarDate;
    private bool _submissionCommitted;
    private int _createdCount;

    private string? _formErrorKey;
    private string? _formErrorDetails;
    private bool _disposed;

    // An empty input means today.
    [ObservableProperty]
    private string _dateInputText = string.Empty;

    [ObservableProperty]
    private string _taskNumber = string.Empty;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _plannedTimeInput = string.Empty;

    [ObservableProperty]
    private bool _isCreating;

    [ObservableProperty]
    private bool _wasTaskCreated;

    public TerminalViewModel(
        TaskService taskService,
        ILocalizationService localization,
        INavigationService navigation,
        IAppSettingsService appSettings)
    {
        _taskService = taskService
            ?? throw new ArgumentNullException(nameof(taskService));

        _localization = localization
            ?? throw new ArgumentNullException(nameof(localization));

        _navigation = navigation
            ?? throw new ArgumentNullException(nameof(navigation));

        _appSettings = appSettings
            ?? throw new ArgumentNullException(nameof(appSettings));

        _localization.PropertyChanged += OnLocalizationChanged;
    }

    public ObservableCollection<SessionTaskItemViewModel>
        SessionTasks { get; } = new();

    public event EventHandler? TaskCreated;

    public bool IsSessionEmpty => SessionTasks.Count == 0;

    public bool CanEditForm => !_disposed && !IsCreating;

    public CultureInfo CalendarCulture =>
        CultureInfo.GetCultureInfo(_localization.CurrentLanguage);

    public string RecentHeading => Text("QuickTaskRecentHeading");
    public string OpenDetailsLabel => Text("QuickTaskOpenDetails");
    public string EmptySessionText => Text("QuickTaskEmptySession");
    public string DateLabel => Text("QuickTaskDateLabel");
    public string NumberLabel => Text("QuickTaskNumberLabel");
    public string TitleLabel => Text("QuickTaskTitleLabel");
    public string TimeLabel => Text("QuickTaskTimeLabel");
    public string DatePlaceholder => Text(_creationDates.IsExplicitlyEmpty
        ? "CreateDateSelectionEmpty"
        : "QuickTaskToday");
    public bool HasMultipleDates => _creationDates.Count > 1;
    public string DateSelectionSummary => HasMultipleDates
        ? TaskCreationDates.Format(_localization, CalendarCulture, "CreateDateCount", _creationDates.Count)
        : string.Empty;
    public string NumberPlaceholder => Text("QuickTaskNumberPlaceholder");
    public string TitlePlaceholder => Text("QuickTaskTitlePlaceholder");
    public string TimePlaceholder => Text("QuickTaskTimePlaceholder");
    public string EnterHint => Text(HasMultipleDates ? "QuickTaskBatchEnterHint" : "QuickTaskEnterHint");

    public string CreateButtonText => IsCreating
        ? Text("QuickTaskCreating")
        : HasMultipleDates
            ? TaskCreationDates.Format(_localization, CalendarCulture, "CreateTaskCount", _creationDates.Count)
            : Text("QuickTaskCreateAction");
    public string CreateButtonToolTip => $"{CreateButtonText}\n{EnterHint}";

    public string CreatedMessage => !WasTaskCreated ? string.Empty
        : _createdCount > 1
            ? TaskCreationDates.Format(_localization, CalendarCulture, "CreatedTaskCount", _createdCount)
            : Text("QuickTaskCreated");

    public string FormErrorMessage
    {
        get
        {
            if (_formErrorKey is null)
                return string.Empty;

            var message = Text(_formErrorKey);

            return _formErrorDetails is null
                ? message
                : string.Format(
                    CalendarCulture,
                    message,
                    _formErrorDetails);
        }
    }

    public DateTime CalendarAnchorDate => _creationDates.LastSelected?.ToDateTime(TimeOnly.MinValue)
        ?? (TryResolveDate(out var date) ? date : DateTime.Today);

    public IReadOnlyList<DateOnly> CalendarDates => _creationDates.ForCalendar(
        TryResolveDate(out var date) ? DateOnly.FromDateTime(date) : null);

    public string CalendarSelectionHint(string modifier) =>
        string.Format(CalendarCulture, Text("CreateDateSelectionHint"), modifier);

    public bool TryResolveDate(out DateTime date)
    {
        if (_creationDates.IsExplicitlyEmpty)
        {
            date = default;
            return false;
        }

        if (_creationDates.LastSelected is { } selected)
        {
            date = selected.ToDateTime(TimeOnly.MinValue);
            return true;
        }

        var value = DateInputText.Trim();

        if (value.Length == 0 ||
            value.Equals(
                "today",
                StringComparison.OrdinalIgnoreCase) ||
            value.Equals(
                "сегодня",
                StringComparison.OrdinalIgnoreCase))
        {
            date = DateTime.Today;
            return true;
        }

        if (value.Equals(
                "tomorrow",
                StringComparison.OrdinalIgnoreCase) ||
            value.Equals(
                "завтра",
                StringComparison.OrdinalIgnoreCase))
        {
            date = DateTime.Today.AddDays(1);
            return true;
        }

        if (DateTime.TryParseExact(
                value,
                DateFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed) ||
            DateTime.TryParse(
                value,
                CalendarCulture,
                DateTimeStyles.None,
                out parsed))
        {
            date = parsed.Date;
            return date != DateTime.MinValue;
        }

        date = default;
        return false;
    }

    public void SelectCalendarDate(DateTime date)
    {
        _creationDates.Reset();
        UpdateCalendarDateText(DateOnly.FromDateTime(date));
    }

    public void ToggleCalendarDate(DateOnly date)
    {
        _creationDates.Toggle(date, TryResolveDate(out var current) ? DateOnly.FromDateTime(current) : null);
        UpdateCalendarDateText(_creationDates.LastSelected);
    }

    private void UpdateCalendarDateText(DateOnly? date)
    {
        _updatingCalendarDate = true;
        try
        {
            DateInputText = date is null || date == DateOnly.FromDateTime(DateTime.Today)
                ? string.Empty
                : date.Value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        }
        finally
        {
            _updatingCalendarDate = false;
        }

        ClearFeedback();
        NotifyDateSelectionChanged();
    }

    private void NotifyDateSelectionChanged()
    {
        OnPropertyChanged(nameof(CalendarDates));
        OnPropertyChanged(nameof(DatePlaceholder));
        OnPropertyChanged(nameof(HasMultipleDates));
        OnPropertyChanged(nameof(DateSelectionSummary));
        OnPropertyChanged(nameof(CreateButtonText));
        OnPropertyChanged(nameof(CreateButtonToolTip));
        OnPropertyChanged(nameof(EnterHint));
        CreateTaskCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanCreateTask))]
    private async Task CreateTaskAsync()
    {
        if (!CanCreateTask())
            return;

        SetFormError(null);
        WasTaskCreated = false;

        if (!TryResolveDate(out var localDate))
        {
            SetFormError("QuickTaskDateRequired");
            return;
        }

        if (string.IsNullOrWhiteSpace(Title))
        {
            SetFormError("QuickTaskTitleRequired");
            return;
        }

        // DC-015:
        // Read the current persisted day length for every
        // new task creation.
        //
        // Do not cache MinutesPerDay in the constructor:
        // the user can change it while Daycord is running.
        //
        // Previously stored durations remain untouched.

        var minutesPerDay =
            _appSettings.Current.MinutesPerDay;

        if (!PlannedDuration.TryParse(
                PlannedTimeInput,
                minutesPerDay,
                out var plannedMinutes))
        {
            SetFormError("QuickTaskInvalidTime");
            return;
        }

        var request = new CreateTaskRequest(
            TaskDate: DateOnly.FromDateTime(localDate),
            Title: Title,
            ShortDescription: null,
            DescriptionMarkdown: null,
            StatusId: null,
            TaskNumber: TaskNumber,
            PlannedMinutes: plannedMinutes);

        var dates = _creationDates.Snapshot();
        var retainedDate = _creationDates.LastSelected;
        IsCreating = true;
        var succeeded = false;

        try
        {
            IReadOnlyList<TaskItem> created;
            try
            {
                created = dates is { Count: > 1 }
                    ? await _taskService.CreateBatchAsync(request, dates, _sessionCancellation.Token)
                    : [await _taskService.CreateAsync(request, _sessionCancellation.Token)];
            }
            catch (OperationCanceledException) when (_sessionCancellation.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                if (!_disposed)
                    SetFormError("QuickTaskCreateError", ex.Message);
                return;
            }

            _submissionCommitted = true;
            if (_disposed)
                return;

            try
            {
                TaskNumber = string.Empty;
                Title = string.Empty;
                PlannedTimeInput = string.Empty;
                if (created.Count > 1)
                {
                    var remainingDate = retainedDate ?? created[0].TaskDate!.Value;
                    SelectCalendarDate(remainingDate.ToDateTime(TimeOnly.MinValue));
                }

                _submissionCommitted = false;
                _createdCount = created.Count;
                WasTaskCreated = true;

                foreach (var task in created)
                    SessionTasks.Add(new SessionTaskItemViewModel(task, plannedMinutes, _localization));

                OnPropertyChanged(nameof(IsSessionEmpty));
                succeeded = true;
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"Quick Task refresh after commit failed: {ex}");
            }
        }
        finally
        {
            if (!_disposed)
            {
                IsCreating = false;
                if (succeeded)
                {
                    try
                    {
                        TaskCreated?.Invoke(this, EventArgs.Empty);
                    }
                    catch (Exception ex)
                    {
                        Trace.WriteLine($"Quick Task completion notification failed: {ex}");
                    }
                }
            }
        }
    }

    // Task Details integration

    [RelayCommand]
    private void OpenSessionTask(
        SessionTaskItemViewModel? item)
    {
        if (_disposed ||
            IsCreating ||
            item is null ||
            _navigation.CurrentPage != PageKind.NewTask ||
            _navigation.IsTaskOpen ||
            !SessionTasks.Contains(item))
        {
            return;
        }

        // Do not change the main section.
        // MainWindow keeps the existing TerminalViewModel alive.
        _navigation.OpenTask(item.Id);
    }

    private bool CanCreateTask() =>
        CanEditForm && !_submissionCommitted && !_creationDates.IsExplicitlyEmpty;

    private string Text(string key) =>
        _localization.GetString(key);

    private void SetFormError(
        string? key,
        string? details = null)
    {
        _formErrorKey = key;
        _formErrorDetails = details;

        OnPropertyChanged(nameof(FormErrorMessage));
    }

    private void ClearFeedback()
    {
        SetFormError(null);
        WasTaskCreated = false;
    }

    partial void OnDateInputTextChanged(string value)
    {
        if (_updatingCalendarDate)
            return;

        _creationDates.Reset();
        ClearFeedback();
        NotifyDateSelectionChanged();
    }

    partial void OnTaskNumberChanged(string value) =>
        ClearFeedback();

    partial void OnTitleChanged(string value) =>
        ClearFeedback();

    partial void OnPlannedTimeInputChanged(string value) =>
        ClearFeedback();

    partial void OnIsCreatingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanEditForm));
        OnPropertyChanged(nameof(CreateButtonText));
        OnPropertyChanged(nameof(CreateButtonToolTip));

        CreateTaskCommand.NotifyCanExecuteChanged();
    }

    partial void OnWasTaskCreatedChanged(bool value) =>
        OnPropertyChanged(nameof(CreatedMessage));

    private void OnLocalizationChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (!string.IsNullOrEmpty(e.PropertyName) &&
            e.PropertyName !=
                nameof(ILocalizationService.CurrentLanguage))
        {
            return;
        }

        OnPropertyChanged(nameof(CalendarCulture));
        OnPropertyChanged(nameof(RecentHeading));
        OnPropertyChanged(nameof(OpenDetailsLabel));
        OnPropertyChanged(nameof(EmptySessionText));
        OnPropertyChanged(nameof(DateLabel));
        OnPropertyChanged(nameof(NumberLabel));
        OnPropertyChanged(nameof(TitleLabel));
        OnPropertyChanged(nameof(TimeLabel));
        OnPropertyChanged(nameof(DatePlaceholder));
        OnPropertyChanged(nameof(DateSelectionSummary));
        OnPropertyChanged(nameof(CreateButtonToolTip));
        OnPropertyChanged(nameof(NumberPlaceholder));
        OnPropertyChanged(nameof(TitlePlaceholder));
        OnPropertyChanged(nameof(TimePlaceholder));
        OnPropertyChanged(nameof(EnterHint));
        OnPropertyChanged(nameof(CreateButtonText));
        OnPropertyChanged(nameof(CreatedMessage));
        OnPropertyChanged(nameof(FormErrorMessage));

        foreach (var task in SessionTasks)
            task.RefreshLocalization();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        _localization.PropertyChanged -= OnLocalizationChanged;

        _sessionCancellation.Cancel();
        _sessionCancellation.Dispose();

        SessionTasks.Clear();
        TaskCreated = null;
    }
}