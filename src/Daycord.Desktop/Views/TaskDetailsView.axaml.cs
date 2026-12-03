using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Daycord.Desktop.ViewModels;

namespace Daycord.Desktop.Views;

public partial class TaskDetailsView : UserControl
{
    private readonly DaycordCalendarView _calendar;
    private readonly Grid _dateSegment;
    private readonly Grid _periodDateSegment;
    private readonly Grid _workDateSegment;
    private readonly StackPanel _previewBlocks;
    private readonly TextBox _titleInput;

    private TaskDetailsViewModel? _connected;
    private bool _attached;

    private CalendarTarget _calendarTarget =
        CalendarTarget.TaskDate;

    private enum CalendarTarget
    {
        TaskDate,
        PlanningPeriod,
        WorkEntry
    }

    public TaskDetailsView()
    {
        AvaloniaXamlLoader.Load(this);

        _calendar =
            Required<DaycordCalendarView>("SharedCalendar");

        _dateSegment =
            Required<Grid>("DateSegment");

        _periodDateSegment =
            Required<Grid>("PeriodDateSegment");

        _workDateSegment =
            Required<Grid>("WorkDateSegment");

        _previewBlocks =
            Required<StackPanel>("PreviewBlocks");

        _titleInput =
            Required<TextBox>("TitleInput");

        _calendar.DateSelected += OnCalendarDateSelected;
        _calendar.DateToggled += OnCalendarDateToggled;

        // Focused controls get the first chance to handle Escape.
        AddHandler(
            InputElement.KeyDownEvent,
            OnDetailsKeyDown,
            RoutingStrategies.Bubble);

        AttachedToVisualTree += (_, _) =>
        {
            _attached = true;
            ConnectViewModel();
        };

        DetachedFromVisualTree += (_, _) =>
        {
            _attached = false;
            _calendar.Close();
            DisconnectViewModel();
        };

        DataContextChanged += (_, _) =>
        {
            if (_attached)
            {
                ConnectViewModel();
            }
        };
    }

    private T Required<T>(string name)
        where T : Control
    {
        return this.FindControl<T>(name)
            ?? throw new InvalidOperationException(
                $"Task Details control '{name}' was not found.");
    }

    private void ConnectViewModel()
    {
        if (ReferenceEquals(_connected, DataContext))
        {
            return;
        }

        DisconnectViewModel();

        if (DataContext is not TaskDetailsViewModel viewModel)
        {
            return;
        }

        _connected = viewModel;

        viewModel.PropertyChanged +=
            OnViewModelPropertyChanged;

        RenderPreview();
        FocusTitleWhenReady(viewModel);
    }

    private void DisconnectViewModel()
    {
        _calendar.Close();

        if (_connected is not null)
        {
            _connected.PropertyChanged -=
                OnViewModelPropertyChanged;
        }

        _connected = null;
        _previewBlocks.Children.Clear();
    }

    private void OnViewModelPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (_connected is not { } viewModel ||
            !ReferenceEquals(sender, viewModel))
        {
            return;
        }

        if (viewModel.IsPreviewMode &&
            e.PropertyName is
                nameof(TaskDetailsViewModel.DescriptionMarkdown) or
                nameof(TaskDetailsViewModel.IsPreviewMode))
        {
            RenderPreview();
        }

        if (e.PropertyName ==
                nameof(TaskDetailsViewModel.IsLoaded) &&
            viewModel.IsLoaded)
        {
            FocusTitleWhenReady(viewModel);
        }

        // Close the popup when modal or busy states begin.
        if (e.PropertyName is
            nameof(TaskDetailsViewModel.IsDiscardConfirmationOpen) or
            nameof(TaskDetailsViewModel.IsSaving) or
            nameof(TaskDetailsViewModel.IsDeletePeriodConfirmationOpen) or
            nameof(TaskDetailsViewModel.IsPeriodEditorOpen) or
            nameof(TaskDetailsViewModel.IsPeriodBusy) or
            nameof(TaskDetailsViewModel.IsDeleteWorkEntryConfirmationOpen) or
            nameof(TaskDetailsViewModel.IsWorkEntryEditorOpen) or
            nameof(TaskDetailsViewModel.IsWorkEntryBusy) or
            nameof(TaskDetailsViewModel.IsTaskNotFound))
        {
            if (viewModel.IsDiscardConfirmationOpen ||
                viewModel.IsSaving ||
                viewModel.IsDeletePeriodConfirmationOpen ||
                viewModel.IsPeriodBusy ||
                viewModel.IsDeleteWorkEntryConfirmationOpen ||
                viewModel.IsWorkEntryBusy ||
                viewModel.IsTaskNotFound ||
                (_calendarTarget == CalendarTarget.PlanningPeriod &&
                 !viewModel.IsPeriodEditorOpen) ||
                (_calendarTarget == CalendarTarget.WorkEntry &&
                 !viewModel.IsWorkEntryEditorOpen))
            {
                _calendar.Close();
            }
        }

        if (!_calendar.IsOpen)
        {
            return;
        }

        // Keep the current month while refreshing selection.
        if (_calendarTarget == CalendarTarget.TaskDate &&
            e.PropertyName is
                nameof(TaskDetailsViewModel.CalendarDates) or
                nameof(TaskDetailsViewModel.DateCulture))
        {
            if (viewModel.IsCreateMode)
            {
                var dates = viewModel.CalendarDates;
                _calendar.RefreshMultiple(
                    dates,
                    dates.Count > 0 ? dates[^1].ToDateTime(TimeOnly.MinValue) : null,
                    viewModel.DateCulture,
                    viewModel.CalendarSelectionHint(DaycordCalendarView.SelectionModifierLabel));
            }
            else
            {
                _calendar.Refresh(TaskSelectedDate(viewModel), viewModel.DateCulture);
            }
        }
        else if (_calendarTarget == CalendarTarget.PlanningPeriod &&
                 e.PropertyName is
                     nameof(TaskDetailsViewModel.PeriodDateInputText) or
                     nameof(TaskDetailsViewModel.DateCulture))
        {
            _calendar.Refresh(
                PeriodSelectedDate(viewModel),
                viewModel.DateCulture);
        }
        else if (_calendarTarget == CalendarTarget.WorkEntry &&
                 e.PropertyName is
                     nameof(TaskDetailsViewModel.WorkDateInputText) or
                     nameof(TaskDetailsViewModel.DateCulture))
        {
            _calendar.Refresh(
                WorkSelectedDate(viewModel),
                viewModel.DateCulture);
        }
    }

    private void OnDetailsKeyDown(
        object? sender,
        KeyEventArgs e)
    {
        if (e.Handled ||
            e.Key != Key.Escape ||
            !_attached ||
            _connected is not { } viewModel)
        {
            return;
        }

        // Dismiss the topmost confirmation safely.
        if (viewModel.IsDiscardConfirmationOpen)
        {
            e.Handled = true;

            if (viewModel.KeepEditingCommand.CanExecute(null))
            {
                viewModel.KeepEditingCommand.Execute(null);
            }

            return;
        }

        if (viewModel.IsDeleteWorkEntryConfirmationOpen)
        {
            e.Handled = true;

            if (viewModel.CancelDeleteWorkEntryCommand.CanExecute(null))
            {
                viewModel.CancelDeleteWorkEntryCommand.Execute(null);
            }

            return;
        }

        if (viewModel.IsDeletePeriodConfirmationOpen)
        {
            e.Handled = true;

            if (viewModel.CancelDeletePeriodCommand.CanExecute(null))
            {
                viewModel.CancelDeletePeriodCommand.Execute(null);
            }

            return;
        }

        if (_calendar.IsOpen)
        {
            _calendar.Close();
            e.Handled = true;
            return;
        }

        // BackCommand already protects unsaved changes.
        e.Handled = true;

        if (viewModel.BackCommand.CanExecute(null))
        {
            viewModel.BackCommand.Execute(null);
        }
    }

    private void FocusTitleWhenReady(
        TaskDetailsViewModel viewModel)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_attached &&
                ReferenceEquals(_connected, viewModel) &&
                viewModel.CanEdit &&
                _titleInput.IsEnabled)
            {
                _titleInput.Focus();
            }
        }, DispatcherPriority.Background);
    }

    private static DateTime? TaskSelectedDate(
        TaskDetailsViewModel viewModel)
    {
        return !string.IsNullOrWhiteSpace(viewModel.DateInputText) &&
               !viewModel.IsDateInputInvalid
            ? viewModel.CalendarAnchorDate.Date
            : null;
    }

    private static DateTime? PeriodSelectedDate(
        TaskDetailsViewModel viewModel)
    {
        return !string.IsNullOrWhiteSpace(
                   viewModel.PeriodDateInputText) &&
               !viewModel.IsPeriodDateInputInvalid
            ? viewModel.PeriodCalendarAnchorDate.Date
            : null;
    }

    private static DateTime? WorkSelectedDate(
        TaskDetailsViewModel viewModel)
    {
        return !string.IsNullOrWhiteSpace(viewModel.WorkDateInputText) &&
               !viewModel.IsWorkDateInputInvalid
            ? viewModel.WorkCalendarAnchorDate.Date
            : null;
    }

    private void OnCalendarButtonClick(
        object? sender,
        RoutedEventArgs e)
    {
        if (_connected is { CanEdit: true })
        {
            OpenCalendar(CalendarTarget.TaskDate);
        }
    }

    private void OnPeriodCalendarButtonClick(
        object? sender,
        RoutedEventArgs e)
    {
        if (_connected is { CanSavePeriod: true })
        {
            OpenCalendar(CalendarTarget.PlanningPeriod);
        }
    }

    private void OnWorkCalendarButtonClick(
        object? sender,
        RoutedEventArgs e)
    {
        if (_connected is { CanSaveWorkEntry: true })
        {
            OpenCalendar(CalendarTarget.WorkEntry);
        }
    }

    private void OpenCalendar(CalendarTarget target)
    {
        if (_connected is not { } viewModel)
        {
            return;
        }

        if (_calendar.IsOpen && _calendarTarget == target)
        {
            _calendar.Close();
            return;
        }

        _calendarTarget = target;

        var placementTarget = target switch
        {
            CalendarTarget.TaskDate => _dateSegment,
            CalendarTarget.PlanningPeriod => _periodDateSegment,
            CalendarTarget.WorkEntry => _workDateSegment,
            _ => throw new ArgumentOutOfRangeException(nameof(target))
        };

        var anchorDate = target switch
        {
            CalendarTarget.TaskDate => viewModel.CalendarAnchorDate,
            CalendarTarget.PlanningPeriod => viewModel.PeriodCalendarAnchorDate,
            CalendarTarget.WorkEntry => viewModel.WorkCalendarAnchorDate,
            _ => throw new ArgumentOutOfRangeException(nameof(target))
        };

        var selectedDate = target switch
        {
            CalendarTarget.TaskDate => TaskSelectedDate(viewModel),
            CalendarTarget.PlanningPeriod => PeriodSelectedDate(viewModel),
            CalendarTarget.WorkEntry => WorkSelectedDate(viewModel),
            _ => throw new ArgumentOutOfRangeException(nameof(target))
        };

        var dates = target == CalendarTarget.TaskDate && viewModel.IsCreateMode
            ? viewModel.CalendarDates
            : null;

        _calendar.Open(
            placementTarget: placementTarget,
            anchorDate: anchorDate,
            selectedDate: selectedDate,
            culture: viewModel.DateCulture,
            placement: PlacementMode.BottomEdgeAlignedLeft,
            selectedDates: dates,
            selectionHint: dates is null ? null : viewModel.CalendarSelectionHint(DaycordCalendarView.SelectionModifierLabel));
    }

    private void OnCalendarDateToggled(DateOnly date)
    {
        if (_calendarTarget == CalendarTarget.TaskDate && _connected is { IsCreateMode: true } viewModel)
            viewModel.ToggleCalendarDate(date);
    }

    private void OnCalendarDateSelected(
        object? sender,
        CalendarDateSelectedEventArgs e)
    {
        if (_connected is not { } viewModel)
        {
            return;
        }

        if (_calendarTarget == CalendarTarget.PlanningPeriod)
        {
            if (viewModel.CanSavePeriod)
            {
                viewModel.SelectPeriodCalendarDate(e.Date);
            }
        }
        else if (_calendarTarget == CalendarTarget.WorkEntry)
        {
            if (viewModel.CanSaveWorkEntry)
            {
                viewModel.SelectWorkCalendarDate(e.Date);
            }
        }
        else if (viewModel.CanEdit)
        {
            viewModel.SelectCalendarDate(e.Date);
        }
    }

    private void OnClearDateClick(
        object? sender,
        RoutedEventArgs e)
    {
        if (_connected is { CanEdit: true } viewModel)
        {
            viewModel.ClearDateCommand.Execute(null);
        }

        _calendar.Close();
    }

    private void OnDateKeyDown(
        object? sender,
        KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        _calendar.Close();
    }

    private void OnPeriodDateKeyDown(
        object? sender,
        KeyEventArgs e)
    {
        OnDateKeyDown(sender, e);
    }

    private void OnWorkDateKeyDown(
        object? sender,
        KeyEventArgs e)
    {
        OnDateKeyDown(sender, e);
    }

    private void RenderPreview()
    {
        NativeMarkdownPreview.Render(
            _previewBlocks,
            _connected?.DescriptionMarkdown);
    }
}