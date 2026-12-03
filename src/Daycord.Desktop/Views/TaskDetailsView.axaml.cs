using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Daycord.Desktop.ViewModels;
using IconPath = Avalonia.Controls.Shapes.Path;

namespace Daycord.Desktop.Views;

public partial class TaskDetailsView : UserControl
{
    private readonly DaycordCalendarView _calendar;
    private readonly Grid _dateSegment;
    private readonly Grid _periodDateSegment;
    private readonly Grid _workDateSegment;
    private readonly TextBox _titleInput;

    private TaskDetailsViewModel? _connected;
    private bool _attached;
    private bool _wideLayout;
    private Control? _layoutFocus;
    private Control? _lastWorkspaceFocus;
    private Control? _panelTrigger;
    private Control? _lastPlanningFocus;
    private Control? _lastWorkFocus;
    private CancellationTokenSource? _panelAnimation;
    private PanelMode _panelMode;
    private bool _returnAfterDelete;
    private bool _showSaveAction;
    private int _saveSlideVersion;

    private static readonly TimeSpan SaveSlideDuration = TimeSpan.FromMilliseconds(220);
    private const double SaveOffscreenOffset = 112;
    private readonly TranslateTransform _saveSlide = new(0, SaveOffscreenOffset);

    private enum PanelMode { Properties, Planning, Work }

    private const double MinimumTwoColumnWidth = 760;
    private const double WorkspaceInset = 18;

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
        InitializeComponent();
        SaveDock.RenderTransform = _saveSlide;
        ConfigureTimeRowMotion(PlanSummaryButton, PlanSummaryHands, PlanSummaryChevron, 18);
        ConfigureTimeRowMotion(WorkSummaryButton, WorkSummaryHand, WorkSummaryChevron, 28);

        _calendar =
            Required<DaycordCalendarView>("SharedCalendar");

        _dateSegment =
            Required<Grid>("DateSegment");

        _periodDateSegment =
            Required<Grid>("PeriodDateSegment");

        _workDateSegment =
            Required<Grid>("WorkDateSegment");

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
            UpdateWorkspaceLayout();
            UpdateBackdrop(HeaderBackdrop);
            UpdatePanelBounds();
        };

        DetachedFromVisualTree += (_, _) =>
        {
            _attached = false;
            HeaderBackdrop.Background = null;
            _panelAnimation?.Cancel();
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
        PropertiesPanel.DataContext = viewModel;

        viewModel.PropertyChanged +=
            OnViewModelPropertyChanged;

        BeginInitialTitleEntry(viewModel);
        UpdateSaveDock();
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
        ResetSaveDock();
        PropertiesPanel.DataContext = null;
        _lastWorkspaceFocus = null;
        _panelTrigger = null;
        _lastPlanningFocus = null;
        _lastWorkFocus = null;
        _returnAfterDelete = false;
        _panelAnimation?.Cancel();
        ShowPanelMode(PanelMode.Properties);
        TitleButton.IsVisible = true;
        TitleEditor.IsVisible = false;
        _layoutFocus = null;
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

        if (e.PropertyName ==
                nameof(TaskDetailsViewModel.IsLoaded) &&
            viewModel.IsLoaded)
        {
            BeginInitialTitleEntry(viewModel);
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

        switch (e.PropertyName)
        {
            case nameof(TaskDetailsViewModel.IsLoaded):
            case nameof(TaskDetailsViewModel.IsDirty):
            case nameof(TaskDetailsViewModel.IsCreateMode):
                UpdateSaveDock();
                break;
            case nameof(TaskDetailsViewModel.IsPeriodEditorOpen)
                when _panelMode == PanelMode.Planning && !viewModel.IsPeriodEditorOpen:
            case nameof(TaskDetailsViewModel.IsWorkEntryEditorOpen)
                when _panelMode == PanelMode.Work && !viewModel.IsWorkEntryEditorOpen:
                ReturnToPropertiesWhenReady(viewModel);
                break;
            case nameof(TaskDetailsViewModel.IsDeletePeriodConfirmationOpen):
            case nameof(TaskDetailsViewModel.IsDeleteWorkEntryConfirmationOpen):
                if (!viewModel.IsDeletePeriodConfirmationOpen && !viewModel.IsDeleteWorkEntryConfirmationOpen &&
                    (viewModel.IsPeriodBusy || viewModel.IsWorkEntryBusy))
                    _returnAfterDelete = true;
                else
                    FocusConfirmation(viewModel);
                break;
            case nameof(TaskDetailsViewModel.IsPeriodBusy):
            case nameof(TaskDetailsViewModel.IsWorkEntryBusy):
                if (_returnAfterDelete && !viewModel.IsPeriodBusy && !viewModel.IsWorkEntryBusy)
                {
                    _returnAfterDelete = false;
                    ReturnToPropertiesWhenReady(viewModel);
                }
                break;
            case nameof(TaskDetailsViewModel.IsDiscardConfirmationOpen):
                FocusConfirmation(viewModel);
                break;
            case nameof(TaskDetailsViewModel.ErrorMessage):
                RevealError(viewModel);
                break;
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

        if (_panelMode != PanelMode.Properties && viewModel.CanEdit)
        {
            e.Handled = true;
            ReturnToProperties();
            return;
        }

        // BackCommand already protects unsaved changes.
        e.Handled = true;

        if (viewModel.BackCommand.CanExecute(null))
        {
            viewModel.BackCommand.Execute(null);
        }
    }

    private void BeginInitialTitleEntry(TaskDetailsViewModel viewModel)
    {
        if (viewModel is { IsLoaded: true, IsCreateMode: true, CanEdit: true } &&
            string.IsNullOrWhiteSpace(viewModel.Title) && !TitleEditor.IsVisible)
            BeginTitleEdit();
    }

    private void OnBeginTitleEdit(object? sender, RoutedEventArgs e) =>
        BeginTitleEdit();

    private void BeginTitleEdit()
    {
        TitleEditor.IsVisible = true;
        TitleButton.IsVisible = false;
        FocusAfterLayout(TitleInput);
    }

    private void OnFinishTitleEdit(object? sender, RoutedEventArgs e) =>
        CompleteTitleEdit(NavigationMethod.Unspecified);

    private void OnTitleKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            e.Handled = true;
            CompleteTitleEdit(NavigationMethod.Tab);
        }
    }

    private void CompleteTitleEdit(NavigationMethod navigationMethod)
    {
        TitleEditor.IsVisible = false;
        TitleButton.IsVisible = true;
        FocusAfterLayout(TitleButton, navigationMethod);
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
            placement: target != CalendarTarget.TaskDate || _wideLayout
                ? PlacementMode.BottomEdgeAlignedRight
                : PlacementMode.BottomEdgeAlignedLeft,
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

    private static void ConfigureTimeRowMotion(Button button, IconPath hand, IconPath chevron, double hoverAngle)
    {
        var rotation = new RotateTransform();
        var offset = new TranslateTransform();
        hand.RenderTransform = rotation;
        chevron.RenderTransform = offset;

        var duration = TimeSpan.FromMilliseconds(180);
        rotation.Transitions = new Transitions
        {
            new DoubleTransition { Property = RotateTransform.AngleProperty, Duration = duration, Easing = new CubicEaseOut() }
        };
        offset.Transitions = new Transitions
        {
            new DoubleTransition { Property = TranslateTransform.XProperty, Duration = duration, Easing = new CubicEaseOut() }
        };

        button.PropertyChanged += (_, e) =>
        {
            if (e.Property != IsPointerOverProperty && e.Property != IsEffectivelyEnabledProperty)
                return;

            var hovered = button.IsPointerOver && button.IsEffectivelyEnabled;
            rotation.Angle = hovered ? hoverAngle : 0;
            offset.X = hovered ? 2.5 : 0;
        };
    }

    private void ResetSaveDock()
    {
        _saveSlideVersion++;
        _showSaveAction = false;
        _saveSlide.Transitions = null;
        _saveSlide.Y = SaveOffscreenOffset;
        SaveButton.Focusable = false;
        SaveButton.IsTabStop = false;
        SaveDock.IsHitTestVisible = false;
        SaveDock.IsVisible = false;
    }

    private void UpdateSaveDock()
    {
        if (_connected is not { IsLoaded: true } viewModel)
            return;

        var show = viewModel.IsCreateMode || viewModel.IsDirty;
        if (show == _showSaveAction)
            return;

        _showSaveAction = show;
        var version = ++_saveSlideVersion;
        var hadFocus = SaveButton.IsFocused;
        SaveButton.Focusable = show;
        SaveButton.IsTabStop = show;
        SaveDock.IsHitTestVisible = show;

        if (show)
            SaveDock.IsVisible = true;
        else if (hadFocus)
            FocusAfterLayout(BackButton, NavigationMethod.Unspecified);

        if (viewModel.IsCreateMode)
        {
            _saveSlide.Y = 0;
            return;
        }

        _saveSlide.Transitions ??= new Transitions
        {
            new DoubleTransition
            {
                Property = TranslateTransform.YProperty,
                Duration = SaveSlideDuration,
                Easing = new CubicEaseOut()
            }
        };

        var hiddenOffset = Math.Max(SaveOffscreenOffset, SaveDock.Bounds.Height + SaveDock.Margin.Bottom);
        _saveSlide.Y = show ? 0 : hiddenOffset;

        if (!show)
        {
            DispatcherTimer.RunOnce(() =>
            {
                if (version == _saveSlideVersion && !_showSaveAction)
                    SaveDock.IsVisible = false;
            }, SaveSlideDuration);
        }
    }

    private void OnWorkspaceSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        UpdateWorkspaceLayout();
        UpdatePanelBounds();
        UpdateBackdrop(HeaderBackdrop);
    }

    private void OnDocumentScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (e.OffsetDelta.Y == 0 || !_attached)
            return;

        // VisualBrush captures the workspace, excluding the floating controls.
        // Invalidate its sampled scene when the document viewport moves.
        if (HeaderBackdrop.Background is VisualBrush backdrop)
        {
            HeaderBackdrop.Background = new VisualBrush
            {
                Visual = Workspace,
                SourceRect = backdrop.SourceRect,
                Stretch = Stretch.Fill
            };
        }
        else
        {
            UpdateBackdrop(HeaderBackdrop);
        }
    }

    private void OnHeaderSizeChanged(object? sender, SizeChangedEventArgs e) =>
        UpdatePanelBounds();

    private void UpdatePanelBounds()
    {
        if (!_attached)
            return;

        var top = Math.Max(64, FloatingHeader.Bounds.Bottom + 8);
        // Keep the document scrollbar at the window edge and reserve a gap on
        // both sides of the floating panel independently of its own width.
        var documentRightInset = _wideLayout ? PropertiesPanel.Width + 2 * WorkspaceInset : WorkspaceInset;
        DocumentContent.Margin = new Thickness(WorkspaceInset, top, documentRightInset, 76);
        SideProperties.Margin = new Thickness(0, top, WorkspaceInset, 76);
        PropertiesPanel.MaxHeight = Math.Max(96, Workspace.Bounds.Height - top - 76);
    }

    private void OnBackdropSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (sender is Border backdrop)
            UpdateBackdrop(backdrop);
    }

    private void UpdateBackdrop(Border backdrop)
    {
        if (!_attached || !backdrop.IsEffectivelyVisible ||
            backdrop.Bounds.Size.Width <= 0 || backdrop.Bounds.Size.Height <= 0)
            return;

        if (backdrop.TranslatePoint(default, Workspace) is not { } origin)
            return;

        var bounds = new Rect(backdrop.Bounds.Size);
        // Sample the underlying workspace for the floating header.
        var sourceRect = new RelativeRect(new Rect(origin, bounds.Size), RelativeUnit.Absolute);
        if (backdrop.Background is VisualBrush brush)
            brush.SourceRect = sourceRect;
        else
            backdrop.Background = new VisualBrush { Visual = Workspace, SourceRect = sourceRect, Stretch = Stretch.Fill };

        if (backdrop.Clip is RectangleGeometry clip)
            clip.Rect = bounds;
        else
            backdrop.Clip = new RectangleGeometry { Rect = bounds };
    }

    private void UpdateWorkspaceLayout()
    {
        if (!_attached)
            return;

        var wide = Workspace.Bounds.Width >= MinimumTwoColumnWidth;
        if (wide == _wideLayout)
            return;

        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Control;
        if (focused is not null && PropertiesPanel.IsVisualAncestorOf(focused))
            _layoutFocus = focused;

        if (_calendar.IsOpen)
        {
            _layoutFocus = _calendarTarget switch
            {
                CalendarTarget.TaskDate => TaskCalendarButton,
                CalendarTarget.PlanningPeriod => PeriodCalendarButton,
                CalendarTarget.WorkEntry => WorkCalendarButton,
                _ => null
            };
            _calendar.Close();
        }

        // Move just the property panel. Its fields, bindings and calendar anchor
        // retain their identity, and the document's ScrollViewer stays in place.
        var previousHost = _wideLayout ? SideProperties : InlineProperties;
        var nextHost = wide ? SideProperties : InlineProperties;
        previousHost.Child = null;
        nextHost.Child = PropertiesPanel;
        Workspace.ColumnDefinitions[1].Width = new GridLength(wide ? PropertiesPanel.Width + WorkspaceInset : 0);
        _wideLayout = wide;
        UpdatePanelBounds();
        if (_layoutFocus is not null)
        {
            Dispatcher.UIThread.Post(() =>
            {
                var restore = _layoutFocus;
                _layoutFocus = null;
                if (CanFocus(restore))
                    restore!.Focus();
            }, DispatcherPriority.Loaded);
        }
    }

    private void OnWorkspaceGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (_connected is not { HasConfirmation: false } || e.NewFocusedElement is not Control control)
            return;

        _lastWorkspaceFocus = control;
        if (PeriodMode.IsVisualAncestorOf(control))
            _lastPlanningFocus = control;
        else if (WorkMode.IsVisualAncestorOf(control))
            _lastWorkFocus = control;
    }

    private void OnGoToPlanning(object? sender, RoutedEventArgs e) =>
        OpenTimeMode(PanelMode.Planning, sender as Control);

    private void OnGoToWorkLog(object? sender, RoutedEventArgs e) =>
        OpenTimeMode(PanelMode.Work, sender as Control);

    private void OpenTimeMode(PanelMode mode, Control? trigger)
    {
        if (_connected is not { CanEdit: true, HasConfirmation: false } viewModel || _panelMode == mode)
            return;

        _calendar.Close();
        _panelTrigger = trigger;
        ChangePanelMode(mode);

        var editorOpen = mode == PanelMode.Planning ? viewModel.IsPeriodEditorOpen : viewModel.IsWorkEntryEditorOpen;
        var previous = mode == PanelMode.Planning ? _lastPlanningFocus : _lastWorkFocus;
        if (editorOpen && CanFocus(previous))
            FocusAfterLayout(previous!);
        else
            FocusAfterLayout(PropertiesBackButton);
    }

    private void OnReturnToProperties(object? sender, RoutedEventArgs e)
    {
        if (_connected is not { CanEdit: true } viewModel)
            return;

        if (viewModel.IsDeletePeriodConfirmationOpen)
            viewModel.CancelDeletePeriodCommand.Execute(null);
        else if (viewModel.IsDeleteWorkEntryConfirmationOpen)
            viewModel.CancelDeleteWorkEntryCommand.Execute(null);

        ReturnToProperties();
    }

    private void ReturnToPropertiesWhenReady(TaskDetailsViewModel viewModel)
    {
        var mode = _panelMode;
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(_connected, viewModel) || mode != _panelMode || mode == PanelMode.Properties ||
                !viewModel.CanCloseTimeDrawer)
                return;

            if (mode == PanelMode.Planning ? viewModel.IsPeriodEditorOpen : viewModel.IsWorkEntryEditorOpen)
                return;

            if (mode == PanelMode.Planning ? viewModel.HasPeriodError : viewModel.HasWorkError)
            {
                FocusAfterLayout(PropertiesBackButton);
                return;
            }

            ReturnToProperties();
        }, DispatcherPriority.Loaded);
    }

    private void ReturnToProperties()
    {
        var fallback = _panelMode == PanelMode.Planning ? PlanSummaryButton : WorkSummaryButton;
        _calendar.Close();
        ChangePanelMode(PanelMode.Properties);
        FocusAfterLayout(_panelTrigger ?? fallback);
        _panelTrigger = null;
    }

    private void ShowPanelMode(PanelMode mode)
    {
        _panelMode = mode;
        PropertiesMode.IsVisible = mode == PanelMode.Properties;
        PeriodMode.IsVisible = PlanningPanelTitle.IsVisible = AddPeriodIconButton.IsVisible = mode == PanelMode.Planning;
        WorkMode.IsVisible = WorkPanelTitle.IsVisible = AddWorkIconButton.IsVisible = mode == PanelMode.Work;
        ModeHeader.IsVisible = mode != PanelMode.Properties;
    }

    private void ChangePanelMode(PanelMode mode)
    {
        _panelAnimation?.Cancel();
        var previous = PropertiesPanel.Bounds.Size;
        ShowPanelMode(mode);
        PanelScroll.Offset = default;

        if (previous.Width > 0 && previous.Height > 0)
            _ = AnimatePanelModeAsync(previous);
    }

    private async Task AnimatePanelModeAsync(Size previous)
    {
        using var cancellation = new CancellationTokenSource();
        _panelAnimation = cancellation;
        try
        {
            PropertiesPanel.Measure(new Size(previous.Width, PropertiesPanel.MaxHeight));
            var targetHeight = PropertiesPanel.DesiredSize.Height;
            var fade = CreatePanelAnimation(OpacityProperty, 0.78, 1)
                .RunAsync(PanelContent, cancellation.Token);
            if (Math.Abs(previous.Height - targetHeight) < 1)
            {
                await fade;
            }
            else
            {
                var resize = CreatePanelAnimation(HeightProperty, previous.Height, targetHeight);
                await Task.WhenAll(resize.RunAsync(PropertiesPanel, cancellation.Token), fade);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            if (ReferenceEquals(_panelAnimation, cancellation))
                _panelAnimation = null;
        }
    }

    private static Animation CreatePanelAnimation(AvaloniaProperty property, double from, double to) =>
        new()
        {
            Duration = TimeSpan.FromMilliseconds(140),
            Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(property, from) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(property, to) } }
            }
        };

    private void OnPeriodEditorRequested(object? sender, RoutedEventArgs e) =>
        FocusAfterLayout(PeriodDateInput);

    private void OnWorkEditorRequested(object? sender, RoutedEventArgs e) =>
        FocusAfterLayout(WorkDateInput);

    private void FocusAfterLayout(Control target, NavigationMethod navigationMethod = NavigationMethod.Tab)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (CanFocus(target))
                target.Focus(navigationMethod);
        }, DispatcherPriority.Loaded);
    }

    private void FocusConfirmation(TaskDetailsViewModel viewModel)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(viewModel, _connected))
                return;

            var target = viewModel.IsDiscardConfirmationOpen ? DiscardKeepButton :
                viewModel.IsDeleteWorkEntryConfirmationOpen ? WorkDeleteCancelButton :
                viewModel.IsDeletePeriodConfirmationOpen ? PeriodDeleteCancelButton :
                CanFocus(_lastWorkspaceFocus) ? _lastWorkspaceFocus : BackButton;

            if (CanFocus(target))
                target!.Focus(NavigationMethod.Tab);
        }, DispatcherPriority.Loaded);
    }

    private void RevealError(TaskDetailsViewModel viewModel)
    {
        Control? field = viewModel.HasTitleError ? _titleInput :
            viewModel.HasStatusError ? StatusInput :
            viewModel.HasTaskDateError ? TaskDateInput :
            viewModel.HasInitialPlanError ? InitialPlanInput : null;
        Control? message = viewModel.HasTitleError ? TitleError :
            viewModel.HasPeriodError ? PeriodError :
            viewModel.HasWorkError ? WorkError :
            viewModel.HasTaskError ? TaskError : null;

        if (field is null && message is null)
            return;

        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(viewModel, _connected) || viewModel.HasConfirmation)
                return;

            if (viewModel.HasTitleError)
                BeginTitleEdit();
            else if (field is not null)
            {
                if (_panelMode != PanelMode.Properties)
                {
                    ChangePanelMode(PanelMode.Properties);
                    _panelTrigger = null;
                }

                FocusAfterLayout(field);
            }

            if (message is { IsEffectivelyVisible: true })
                message.BringIntoView();
        }, DispatcherPriority.Loaded);
    }

    private bool CanFocus(Control? control) =>
        _attached &&
        control is { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } &&
        this.IsVisualAncestorOf(control);
}
