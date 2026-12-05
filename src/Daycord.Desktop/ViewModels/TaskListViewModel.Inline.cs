using CommunityToolkit.Mvvm.Input;
using Daycord.Core.Application.Models;
using Daycord.Core.Domain.Entities;

namespace Daycord.Desktop.ViewModels;

public sealed partial class TaskListViewModel
{
    private IReadOnlyList<TaskStatusDefinition> _inlineStatuses = [];
    private CancellationTokenSource? _inlineRead;
    private (Guid TaskId, TaskInlineField Field)? _pendingInlineRefresh;
    private bool _isRefreshingInline;

    internal TaskListInlineEditor? InlineEditor { get; private set; }
    internal event Action? InlineChanged;
    internal event Action? InlineRowsChanging;
    internal event Action? InlineRowsChanged;
    internal event Action? InlineRefreshCompleted;
    internal bool IsInlineRefreshing => _isRefreshingInline;
    internal string InlineText(string key) => Text(key);

    public bool HasInlineRefreshError => _pendingInlineRefresh.HasValue;
    public string InlineRefreshError => Text("TaskInlineRefreshError");

    internal IReadOnlyList<TaskListStatusOption> InlineStatusOptions =>
        StatusOptions.Where(option => option.StatusId.HasValue).ToArray();

    internal void RequestInline(TaskListRowViewModel row, TaskInlineField field)
    {
        if (!CanOpenTaskFromList(row) || _isRefreshingInline || HasInlineRefreshError)
            return;

        if (InlineEditor is { } current && current.Row.Id == row.Id && current.Field == field)
        {
            RequestLeaveInline(() => { });
            return;
        }

        RequestLeaveInline(() =>
        {
            if (!CanOpenTaskFromList(row))
                return;

            SelectedTask = row;
            var editor = new TaskListInlineEditor(row, field);
            InlineEditor = editor;
            if (field == TaskInlineField.Status)
                InlineChanged?.Invoke();
            else
                _ = LoadInlineRecordsAsync(editor);
        });
    }

    internal void RequestLeaveInline(Action continuation)
    {
        if (InlineEditor is not { } editor)
        {
            continuation();
            return;
        }

        if (editor.IsSaving || editor.PendingAction is not null)
            return;

        if (editor.IsDirty)
        {
            editor.PendingAction = () =>
            {
                CloseInline();
                continuation();
            };
            InlineChanged?.Invoke();
            return;
        }

        CloseInline();
        continuation();
    }

    internal void ResolveInlineDiscard(bool discard)
    {
        if (InlineEditor is not { PendingAction: { } next } editor)
            return;
        editor.PendingAction = null;
        if (discard)
            next();
        else
            InlineChanged?.Invoke();
    }

    internal void CloseInline()
    {
        if (InlineEditor is null || InlineEditor.IsSaving)
            return;

        _inlineRead?.Cancel();
        _inlineRead = null;
        InlineEditor = null;
        InlineChanged?.Invoke();
    }

    internal void SwitchInlineRecord(TaskInlineRecord? record, bool showRecords = false)
    {
        if (InlineEditor is not { IsSaving: false, IsLoading: false, PendingAction: null } editor)
            return;

        void Switch()
        {
            if (showRecords)
                editor.ShowRecords();
            else
                editor.OpenForm(record, _appSettings.Current.MinutesPerDay);
            InlineChanged?.Invoke();
        }

        if (editor.IsDirty)
        {
            editor.PendingAction = Switch;
            InlineChanged?.Invoke();
        }
        else
        {
            Switch();
        }
    }

    internal Task RetryInlineLoadAsync() => InlineEditor is { IsLoading: false, IsSaving: false } editor
        ? LoadInlineRecordsAsync(editor)
        : Task.CompletedTask;

    private async Task LoadInlineRecordsAsync(TaskListInlineEditor editor)
    {
        using var cancellation = new CancellationTokenSource();
        _inlineRead = cancellation;
        editor.IsLoading = true;
        editor.ErrorKey = null;
        InlineChanged?.Invoke();

        try
        {
            var records = await Task.Run(() => ReadInlineRecordsAsync(editor.Row.Id, editor.Field, cancellation.Token),
                cancellation.Token);
            if (ReferenceEquals(InlineEditor, editor) && !cancellation.IsCancellationRequested)
                editor.Initialize(records, _appSettings.Current.MinutesPerDay);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception)
        {
            editor.ErrorKey = "TaskInlineReadError";
        }
        finally
        {
            if (ReferenceEquals(_inlineRead, cancellation))
                _inlineRead = null;
            if (ReferenceEquals(InlineEditor, editor))
            {
                editor.IsLoading = false;
                InlineChanged?.Invoke();
            }
        }
    }

    private async Task<IReadOnlyList<TaskInlineRecord>> ReadInlineRecordsAsync(
        Guid taskId, TaskInlineField field, CancellationToken token = default)
    {
        if (field == TaskInlineField.Planned)
            return (await _tasks.ListPlanningPeriodsAsync(taskId, token))
                .Select(record => new TaskInlineRecord(record.Id, record.PlannedDate, record.PlannedMinutes)).ToArray();

        return (await _tasks.ListWorkEntriesAsync(taskId, token))
            .Select(record => new TaskInlineRecord(record.Id, record.WorkDate, record.ActualMinutes,
                record.WorkDescription, record.Note)).ToArray();
    }

    internal async Task SaveInlineStatusAsync(Guid statusId)
    {
        if (InlineEditor is not { Field: TaskInlineField.Status, IsSaving: false } editor)
            return;
        if (editor.Row.StatusId == statusId)
        {
            CloseInline();
            return;
        }

        var definition = _inlineStatuses.FirstOrDefault(status => status.Id == statusId);
        if (definition is null)
            return;
        if (!await WriteInlineAsync(editor, () => _tasks.ChangeStatusAsync(editor.Row.Id, statusId)))
            return;

        editor.Row.UpdateStatus(definition);
        await RefreshCommittedInlineAsync(editor);
    }

    internal async Task SaveInlineTimeAsync()
    {
        if (InlineEditor is not { IsForm: true, IsSaving: false, PendingAction: null } editor)
            return;

        var validDate = TaskTimeDateInput.TryParse(editor.DateInput.Trim(), CalendarCulture, out var date) && date != default;
        var validDuration = PlannedDuration.TryParseRequired(editor.DurationInput, editor.MinutesPerDay, out var minutes);
        if (!validDate || !validDuration)
        {
            editor.ErrorKey = validDate ? "TaskInlineDurationInvalid" : "TaskInlineDateInvalid";
            InlineChanged?.Invoke();
            return;
        }

        var taskId = editor.Row.Id;
        var recordId = editor.Record?.Id;
        var description = editor.DescriptionInput;
        var note = editor.NoteInput;
        Task Write() => editor.Field == TaskInlineField.Planned
            ? recordId is Guid periodId
                ? _tasks.UpdatePlanningPeriodAsync(taskId, periodId, date, minutes)
                : _tasks.AddPlanningPeriodAsync(taskId, date, minutes)
            : recordId is Guid workId
                ? _tasks.UpdateWorkEntryAsync(taskId, workId, date, minutes, description, note)
                : _tasks.AddWorkEntryAsync(taskId, date, minutes, description, note);

        if (await WriteInlineAsync(editor, Write))
            await RefreshCommittedInlineAsync(editor);
    }

    private async Task<bool> WriteInlineAsync(TaskListInlineEditor editor, Func<Task> write)
    {
        editor.IsSaving = true;
        editor.ErrorKey = null;
        InlineChanged?.Invoke();
        try
        {
            await Task.Run(write);
            return true;
        }
        catch (KeyNotFoundException)
        {
            editor.ErrorKey = "TaskInlineMissing";
        }
        catch (Exception)
        {
            editor.ErrorKey = "TaskInlineWriteError";
        }

        editor.IsSaving = false;
        InlineChanged?.Invoke();
        return false;
    }

    private async Task RefreshCommittedInlineAsync(TaskListInlineEditor editor)
    {
        // Stop an earlier query from publishing a snapshot taken before this write.
        _loadCancellation?.Cancel();
        _loadCancellation = null;
        ++_loadVersion;
        IsLoading = false;
        IsReadingTasks = false;

        editor.IsSaving = false;
        _pendingInlineRefresh = (editor.Row.Id, editor.Field);
        _isRefreshingInline = true;
        CloseInline();
        await RefreshInlineAsync();
    }

    [RelayCommand]
    private Task RetryInlineRefreshAsync() => _isRefreshingInline ? Task.CompletedTask : RefreshInlineAsync();

    private async Task RefreshInlineAsync()
    {
        if (_pendingInlineRefresh is not { } pending || _disposed)
            return;

        _isRefreshingInline = true;
        try
        {
            if (pending.Field != TaskInlineField.Status)
            {
                var records = await Task.Run(() => ReadInlineRecordsAsync(pending.TaskId, pending.Field));
                _rows.FirstOrDefault(row => row.Id == pending.TaskId)?.UpdateTime(
                    pending.Field, records.Count == 0 ? null : records.Sum(record => (long)record.Minutes));
            }
            else if (SelectedSort?.Field == TaskSortField.Status)
            {
                var query = BuildQuery();
                var result = await Task.Run(() => _tasks.ListAsync(query));
                if (_disposed)
                    return;
                InlineRowsChanging?.Invoke();
                ApplyTasks(result);
                InlineRowsChanged?.Invoke();
            }
            else if (SelectedStatus?.StatusId is Guid filter &&
                     _rows.FirstOrDefault(row => row.Id == pending.TaskId) is { } row &&
                     row.StatusId != filter)
            {
                InlineRowsChanging?.Invoke();
                _rows.Remove(row);
                if (ReferenceEquals(SelectedTask, row))
                    SelectedTask = null;
                NotifyEmptyState();
                InlineRowsChanged?.Invoke();
            }

            _pendingInlineRefresh = null;
        }
        catch (Exception)
        {
            // Keep the committed change. Retry only this read.
        }
        finally
        {
            _isRefreshingInline = false;
            OnPropertyChanged(nameof(HasInlineRefreshError));
            InlineRefreshCompleted?.Invoke();
        }
    }

    private void SetInlineGuardedFilter<T>(ref T field, T value, Action retry, Action<T> changed,
        [System.Runtime.CompilerServices.CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        if (GuardInlineMutation(retry))
        {
            // Restore the displayed value after an attempted two-way binding change.
            Avalonia.Threading.Dispatcher.UIThread.Post(() => OnPropertyChanged(property));
            return;
        }
        if (SetProperty(ref field, value, property))
            changed(value);
    }

    private bool GuardInlineMutation(Action continuation)
    {
        if (_suppressReload)
            return false;
        if (_isRefreshingInline)
            return true;
        if (InlineEditor is null)
            return false;
        RequestLeaveInline(continuation);
        return true;
    }
}
