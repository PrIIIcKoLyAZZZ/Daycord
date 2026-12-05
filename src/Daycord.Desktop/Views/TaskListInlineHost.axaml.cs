using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Automation;
using Daycord.Desktop.ViewModels;
using Path = Avalonia.Controls.Shapes.Path;

namespace Daycord.Desktop.Views;

public partial class TaskListInlineHost : UserControl
{
    private readonly Border _surface;
    private readonly Panel _contentFrame;
    private readonly ScrollViewer _editorScroll;
    private readonly Path _headingIcon;
    private readonly TextBlock _editorTitle;
    private readonly TextBlock _taskTitle;
    private readonly Button _backToRecords;
    private readonly ProgressBar _progress;
    private readonly Grid _modeSwitch;
    private readonly Border _modeIndicator;
    private readonly Button _recordsMode;
    private readonly Button _newMode;
    private readonly Panel _editorContext;
    private readonly StackPanel _statusOptions;
    private readonly ItemsControl _recordList;
    private readonly StackPanel _editorHeader;
    private readonly StackPanel _editorBody;
    private readonly StackPanel _editorFooter;
    private readonly StackPanel _recordForm;
    private readonly Grid _dateAndDuration;
    private readonly StackPanel _dateField;
    private readonly TextBlock _dateLabel;
    private readonly Grid _dateSegment;
    private readonly TextBox _dateInput;
    private readonly Button _calendarButton;
    private readonly StackPanel _durationField;
    private readonly TextBlock _durationLabel;
    private readonly TextBox _durationInput;
    private readonly StackPanel _workFields;
    private readonly TextBlock _descriptionLabel;
    private readonly TextBox _descriptionInput;
    private readonly TextBlock _noteLabel;
    private readonly TextBox _noteInput;
    private readonly Image _outgoingContext;
    private readonly TextBlock _errorText;
    private readonly Button _retryLoad;
    private readonly Grid _formActions;
    private readonly Button _cancelButton;
    private readonly Button _saveButton;
    private readonly StackPanel _discardPrompt;
    private readonly TextBlock _discardMessage;
    private readonly Button _keepButton;
    private readonly Button _discardButton;
    private readonly DaycordCalendarView _calendar;

    private readonly DispatcherTimer _frames = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly TranslateTransform _contextOffset = new();
    private readonly TranslateTransform _outgoingOffset = new();
    private readonly TranslateTransform _indicatorOffset = new();
    private TaskListViewModel? _owner;
    private TaskListInlineEditor? _editor;
    private TaskInlineRecord? _record;
    private bool _wasForm;
    private bool _wasNew;
    private bool _wasLoading;
    private bool _wasSaving;
    private bool _wasConfirming;
    private string? _error;
    private string? _language;
    private Rect? _anchor;
    private long _started;
    private long _contextStarted;
    private double _contextDirection;
    private double _indicatorStart;
    private double _indicatorTarget;
    private double _indicatorPosition;
    private int _duration;
    private Frame _from;
    private Frame _to;
    private Frame _frame;
    private bool _closing;
    private BoxShadow? _shadow;
    private double _corner;
    private double _layoutWidth;
    private bool _resizeQueued;

    private readonly record struct Frame(Rect Bounds, double Open, double Opacity);

    public TaskListInlineHost()
    {
        AvaloniaXamlLoader.Load(this);
        _surface = Required<Border>("Surface");
        _contentFrame = Required<Panel>("ContentFrame");
        _editorScroll = Required<ScrollViewer>("EditorScroll");
        _headingIcon = Required<Path>("HeadingIcon");
        _editorTitle = Required<TextBlock>("EditorTitle");
        _taskTitle = Required<TextBlock>("TaskTitle");
        _backToRecords = Required<Button>("BackToRecords");
        _progress = Required<ProgressBar>("Progress");
        _modeSwitch = Required<Grid>("ModeSwitch");
        _modeIndicator = Required<Border>("ModeIndicator");
        _recordsMode = Required<Button>("RecordsMode");
        _newMode = Required<Button>("NewMode");
        _editorContext = Required<Panel>("EditorContext");
        _statusOptions = Required<StackPanel>("StatusOptions");
        _recordList = Required<ItemsControl>("RecordList");
        _editorHeader = Required<StackPanel>("EditorHeader");
        _editorBody = Required<StackPanel>("EditorBody");
        _editorFooter = Required<StackPanel>("EditorFooter");
        _editorHeader.SizeChanged += OnContentSizeChanged;
        _editorBody.SizeChanged += OnContentSizeChanged;
        _editorFooter.SizeChanged += OnContentSizeChanged;
        _recordForm = Required<StackPanel>("RecordForm");
        _dateAndDuration = Required<Grid>("DateAndDuration");
        _dateField = Required<StackPanel>("DateField");
        _dateLabel = Required<TextBlock>("DateLabel");
        _dateSegment = Required<Grid>("DateSegment");
        _dateInput = Required<TextBox>("DateInput");
        _calendarButton = Required<Button>("CalendarButton");
        _durationField = Required<StackPanel>("DurationField");
        _durationLabel = Required<TextBlock>("DurationLabel");
        _durationInput = Required<TextBox>("DurationInput");
        _workFields = Required<StackPanel>("WorkFields");
        _descriptionLabel = Required<TextBlock>("DescriptionLabel");
        _descriptionInput = Required<TextBox>("DescriptionInput");
        _noteLabel = Required<TextBlock>("NoteLabel");
        _noteInput = Required<TextBox>("NoteInput");
        _outgoingContext = Required<Image>("OutgoingContext");
        _errorText = Required<TextBlock>("ErrorText");
        _retryLoad = Required<Button>("RetryLoad");
        _formActions = Required<Grid>("FormActions");
        _cancelButton = Required<Button>("CancelButton");
        _saveButton = Required<Button>("SaveButton");
        _discardPrompt = Required<StackPanel>("DiscardPrompt");
        _discardMessage = Required<TextBlock>("DiscardMessage");
        _keepButton = Required<Button>("KeepButton");
        _discardButton = Required<Button>("DiscardButton");
        _calendar = Required<DaycordCalendarView>("Calendar");

        _editorContext.RenderTransform = _contextOffset;
        _outgoingContext.RenderTransform = _outgoingOffset;
        _modeIndicator.RenderTransform = _indicatorOffset;
        _frames.Tick += (_, _) => Advance(Stopwatch.GetTimestamp());
        _calendar.DateSelected += (_, args) =>
        {
            if (_editor is { IsForm: true, IsSaving: false, PendingAction: null })
                _editor.DateInput = TaskTimeDateInput.Format(DateOnly.FromDateTime(args.Date));
        };
        _contentFrame.AddHandler(KeyDownEvent, OnEditorKey, RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, _) => Reset();
    }

    private T Required<T>(string name) where T : Control =>
        this.FindControl<T>(name)
        ?? throw new InvalidOperationException($"Inline editor control '{name}' was not found.");

    internal bool CalendarOpen => _calendar.IsOpen;
    internal bool IsClosing => _closing;

    internal void FadeClosingSurface()
    {
        if (_closing && _to.Open <= 0)
            AnimateTo(_frame with { Opacity = 0 }, 140);
    }

    internal bool ContainsInput(object? source) => source is Visual visual &&
        (ReferenceEquals(visual, _contentFrame) || visual.GetVisualAncestors().Contains(_contentFrame));

    internal void RenderEditor(TaskListViewModel owner, Rect? anchor)
    {
        _owner = owner;
        var editor = owner.InlineEditor;
        if (editor is null)
        {
            if (_editor is null)
                return;

            CloseCalendar();
            _editor = null;
            _contentFrame.IsHitTestVisible = false;
            _contentFrame.IsEnabled = false;
            _closing = true;
            var end = anchor is { } cell ? new Frame(cell, 0, 0) : _frame with { Opacity = 0 };
            AnimateTo(end, 220);
            return;
        }

        var changedEditor = !ReferenceEquals(_editor, editor);
        var language = owner.CalendarCulture.Name;
        var languageChanged = language != _language;
        var changedContext = !changedEditor && (_wasForm != editor.IsForm || _wasNew != editor.IsNew ||
                                                !ReferenceEquals(_record, editor.Record));
        var firstForm = editor.IsForm && (changedEditor || changedContext || _wasLoading);
        var confirming = editor.PendingAction is not null;
        var restoreFocus = (_wasConfirming && !confirming) || (_wasSaving && !editor.IsSaving);
        var oldAnchor = _anchor;
        var hadSurface = _surface.IsVisible;
        var contentChanged = changedEditor || changedContext || languageChanged ||
                             _wasLoading != editor.IsLoading || _wasSaving != editor.IsSaving ||
                             _wasConfirming != confirming || _error != editor.ErrorKey;

        if (changedEditor)
            FinishContextTransition();
        else if (changedContext)
            CaptureOutgoingContext();

        _editor = editor;
        _anchor = anchor;
        _language = language;
        _record = editor.Record;
        _wasForm = editor.IsForm;
        _wasNew = editor.IsNew;
        _wasLoading = editor.IsLoading;
        _wasSaving = editor.IsSaving;
        _wasConfirming = confirming;
        _error = editor.ErrorKey;
        _closing = false;

        if (!hadSurface)
        {
            _corner = _surface.CornerRadius.TopLeft;
            _shadow = _surface.BoxShadow.Count > 0 ? _surface.BoxShadow[0] : null;
        }

        _surface.IsVisible = true;
        _contentFrame.IsVisible = true;
        _contentFrame.IsHitTestVisible = true;
        _contentFrame.IsEnabled = true;

        if (contentChanged)
        {
            UpdateContent(editor, changedEditor || languageChanged);
            _editorHeader.InvalidateMeasure();
            _editorBody.InvalidateMeasure();
            _editorFooter.InvalidateMeasure();
            QueueContentResize();
        }

        var viewport = Bounds.Size;
        if (viewport.Width < 1 || viewport.Height < 1)
            return;

        var width = Math.Min(Math.Max(1, viewport.Width - 16), editor.Field == TaskInlineField.Status ? 230 : 382);
        var stacked = width < 294;
        Grid.SetColumn(_durationField, stacked ? 0 : 1);
        Grid.SetRow(_durationField, stacked ? 1 : 0);
        Grid.SetColumnSpan(_dateField, stacked ? 2 : 1);
        Grid.SetColumnSpan(_durationField, stacked ? 2 : 1);
        _dateAndDuration.RowSpacing = stacked ? 6 : 0;
        _dateAndDuration.ColumnSpacing = stacked ? 0 : 8;

        if (contentChanged || Math.Abs(width - _layoutWidth) > 0.01)
        {
            _layoutWidth = width;
            _modeIndicator.Width = Math.Max(0, (width - 24) / 2 - 4);
            _indicatorStart = _indicatorPosition;
            _indicatorTarget = editor.IsNew ? (width - 24) / 2 : 0;
            if (changedEditor || !changedContext)
            {
                _indicatorStart = _indicatorTarget;
                _indicatorPosition = _indicatorTarget;
                _indicatorOffset.X = _indicatorPosition;
            }
            else
            {
                _contextStarted = Stopwatch.GetTimestamp();
                _contextDirection = editor.IsForm && _indicatorTarget >= _indicatorStart ? 1 : -1;
                _frames.Start();
                _contextOffset.X = 14 * _contextDirection;
                _editorContext.Opacity = 0.32;
            }
        }

        var target = MeasureTarget(viewport, width);
        if (!hadSurface)
        {
            _frame = anchor is { } cell
                ? new Frame(cell, 0, 1)
                : new Frame(target, 1, 0);
            Apply(_frame, clipContents: true);
        }

        if (_to.Bounds != target || _to.Opacity < 1 || !hadSurface || changedContext)
        {
            var moved = !contentChanged && oldAnchor != anchor && _frame.Open >= 1;
            AnimateTo(new Frame(target, 1, 1), moved ? 0 : changedEditor ? 280 : 245);
        }

        if (changedContext || changedEditor)
        {
            CloseCalendar();
            _editorScroll.Offset = default;
        }

        if (languageChanged && _calendar.IsOpen)
            _calendar.Refresh(ReadCalendarDate(editor), owner.CalendarCulture);

        if (confirming && !_keepButton.IsFocused)
            FocusSoon(editor, _keepButton);
        else if (firstForm || restoreFocus && editor.IsForm)
            FocusSoon(editor, _durationInput, selectDuration: firstForm && !editor.IsNew);
        else if (editor.ErrorKey == "TaskInlineDateInvalid")
            FocusSoon(editor, _dateInput);
        else if (editor.ErrorKey == "TaskInlineDurationInvalid")
            FocusSoon(editor, _durationInput);
        else if (changedEditor && editor.Field == TaskInlineField.Status)
            FocusSoon(editor, _statusOptions.Children.OfType<Button>().FirstOrDefault(button => button.Classes.Contains("current"))
                              ?? _statusOptions.Children.OfType<Button>().FirstOrDefault());
        else if (!editor.IsForm && (changedContext || contentChanged && !editor.IsLoading || restoreFocus))
            FocusSoon(editor, _retryLoad.IsVisible ? _retryLoad :
                editor.Field == TaskInlineField.Status ? _statusOptions.Children.OfType<Button>().FirstOrDefault() : _recordList);
    }

    private void OnContentSizeChanged(object? sender, SizeChangedEventArgs args) => QueueContentResize();

    private void QueueContentResize()
    {
        if (_resizeQueued || _editor is null)
            return;

        _resizeQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _resizeQueued = false;
            if (_editor is null || _closing || _layoutWidth <= 0 || Bounds.Height <= 0)
                return;

            var target = MeasureTarget(Bounds.Size, _layoutWidth);
            if (target != _to.Bounds)
                AnimateTo(new Frame(target, 1, 1), 245);
        }, DispatcherPriority.Loaded);
    }

    private Rect MeasureTarget(Size viewport, double width)
    {
        const double contentPadding = 24;
        var available = new Size(Math.Max(1, width - contentPadding), double.PositiveInfinity);

        // Measure the three regions against the final width. The animated
        // surface only clips the presentation and cannot constrain measurement.
        _editorHeader.Measure(available);
        _editorFooter.Measure(available);
        _editorBody.Measure(available);
        var chromeHeight = contentPadding + _editorHeader.DesiredSize.Height + _editorFooter.DesiredSize.Height;
        var desiredBodyHeight = Math.Ceiling(_editorBody.DesiredSize.Height);
        var bodyHeight = Math.Min(desiredBodyHeight, Math.Max(0, viewport.Height - 16 - chromeHeight));

        _editorScroll.VerticalScrollBarVisibility = bodyHeight < desiredBodyHeight
            ? ScrollBarVisibility.Auto
            : ScrollBarVisibility.Hidden;
        _editorScroll.Height = bodyHeight;
        _contentFrame.Width = width;
        _contentFrame.Height = chromeHeight + bodyHeight;
        return Place(_anchor, viewport, width, _contentFrame.Height);
    }

    private void UpdateContent(TaskListInlineEditor editor, bool rebuildOptions)
    {
        var owner = _owner!;
        var isStatus = editor.Field == TaskInlineField.Status;
        var actual = editor.Field == TaskInlineField.Actual;
        string Text(string resourceKey) => owner.InlineText(resourceKey);

        _editorTitle.Text = Text(isStatus ? "TaskListColumnStatus" : actual ? "TaskInlineActual" : "TaskInlinePlan");
        _taskTitle.Text = editor.Row.Title;
        ToolTip.SetTip(_taskTitle, editor.Row.Title);
        _headingIcon.Data = this.FindResource(isStatus ? "StatusIcon" : actual ? "StopwatchFaceIcon" : "CalendarPickerIcon") as Geometry;
        _progress.IsVisible = editor.IsLoading || editor.IsSaving;
        _statusOptions.IsVisible = isStatus;
        _recordList.IsVisible = !isStatus && !editor.IsLoading && !editor.IsForm && editor.Records.Count > 0;
        _recordForm.IsVisible = editor.IsForm;
        _recordForm.DataContext = editor;
        _modeSwitch.IsVisible = !isStatus && editor.Records.Count > 0;
        _recordsMode.Content = Text(editor.Records.Count == 1 ? "TaskInlineCurrent" : "TaskInlineRecords");
        _newMode.Content = Text("TaskInlineNew");
        SetActiveMode(_recordsMode, !editor.IsNew);
        SetActiveMode(_newMode, editor.IsNew);
        AutomationProperties.SetHelpText(_recordsMode, editor.IsNew ? null : Text("TaskInlineSelected"));
        AutomationProperties.SetHelpText(_newMode, editor.IsNew ? Text("TaskInlineSelected") : null);

        _backToRecords.IsVisible = editor.Records.Count > 1 && editor.IsForm && !editor.IsNew;
        AutomationProperties.SetName(_backToRecords, Text("TaskInlineRecords"));
        ToolTip.SetTip(_backToRecords, Text("TaskInlineRecords"));
        _dateLabel.Text = Text(actual ? "WorkDate" : "PlanningDate");
        _durationLabel.Text = Text(actual ? "WorkDuration" : "PlanningDuration");
        _descriptionLabel.Text = Text("WorkDescription");
        _noteLabel.Text = Text("WorkNote");
        _durationInput.PlaceholderText = Text("QuickTaskTimePlaceholder");
        ToolTip.SetTip(_durationInput, Text("QuickTaskInvalidTime"));
        AutomationProperties.SetName(_dateInput, _dateLabel.Text);
        AutomationProperties.SetName(_durationInput, _durationLabel.Text);
        AutomationProperties.SetName(_descriptionInput, _descriptionLabel.Text);
        AutomationProperties.SetName(_noteInput, _noteLabel.Text);
        AutomationProperties.SetName(_calendarButton, Text("TaskDetailsOpenCalendar"));
        ToolTip.SetTip(_calendarButton, Text("TaskDetailsOpenCalendar"));
        _cancelButton.Content = Text("TaskDetailsCancel");
        _saveButton.Content = Text(editor.IsSaving ? "TaskDetailsSaving" : actual ? "WorkSaveEntry" : "PlanningSave");
        _retryLoad.Content = Text("TaskListRefresh");
        _formActions.IsVisible = editor.IsForm && editor.PendingAction is null;
        _editorFooter.IsVisible = editor.IsForm || editor.PendingAction is not null;
        _workFields.IsVisible = actual;
        _errorText.IsVisible = editor.ErrorKey is not null;
        _errorText.Text = editor.ErrorKey is { } key ? Text(key) : string.Empty;
        _retryLoad.IsVisible = editor.ErrorKey == "TaskInlineReadError";
        var canInteract = !editor.IsSaving && editor.PendingAction is null;
        _dateInput.Classes.Set("invalid", editor.ErrorKey == "TaskInlineDateInvalid");
        _durationInput.Classes.Set("invalid", editor.ErrorKey == "TaskInlineDurationInvalid");
        _statusOptions.IsEnabled = canInteract;
        _modeSwitch.IsEnabled = canInteract;
        _backToRecords.IsEnabled = canInteract;
        _recordList.IsEnabled = canInteract;
        _recordForm.IsEnabled = canInteract;
        _formActions.IsEnabled = canInteract;
        _discardPrompt.IsVisible = editor.PendingAction is not null;
        _discardMessage.Text = Text("TaskInlineDiscardPrompt");
        _keepButton.Content = Text("TaskDetailsKeepEditing");
        _discardButton.Content = Text("TaskDetailsDiscard");

        if (isStatus && rebuildOptions)
            BuildStatusOptions(owner, editor);

        if (_recordList.IsVisible && (rebuildOptions || _recordList.ItemsSource is null ||
                                    !ReferenceEquals(_recordList.Tag, editor.Records)))
        {
            _recordList.Tag = editor.Records;
            _recordList.ItemsSource = editor.Records.Select(record => new TaskInlineDisplayRecord(record,
                record.Date.ToString("d", owner.CalendarCulture), editor.Row.FormatDuration(record.Minutes))).ToArray();
        }
    }

    private static void SetActiveMode(Button button, bool active)
    {
        button.Classes.Set("active-mode", active);
        button.Focusable = !active;
        button.IsTabStop = !active;
    }

    private void BuildStatusOptions(TaskListViewModel owner, TaskListInlineEditor editor)
    {
        _statusOptions.Children.Clear();
        foreach (var option in owner.InlineStatusOptions)
        {
            var active = option.StatusId == editor.Row.StatusId;
            var button = new Button { Tag = option.StatusId };
            button.Classes.Add("inline-option");
            button.Classes.Set("current", active);
            AutomationProperties.SetName(button, option.Label);
            if (active)
                AutomationProperties.SetHelpText(button, owner.InlineText("TaskInlineSelected"));

            var item = new Grid { ColumnDefinitions = new ColumnDefinitions("*,18"), ColumnSpacing = 6 };
            item.Children.Add(new TextBlock { Text = option.Label, TextWrapping = TextWrapping.Wrap });
            if (active)
            {
                var check = new Path
                {
                    Data = this.FindResource("CompleteEditIcon") as Geometry,
                    [!Avalonia.Controls.Shapes.Shape.StrokeProperty] = new DynamicResourceExtension("NavigationAccent"),
                    StrokeThickness = 1.6, Width = 13, Height = 13, Stretch = Stretch.Uniform,
                    VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                };
                Grid.SetColumn(check, 1);
                item.Children.Add(check);
            }

            button.Content = item;
            button.Click += OnStatusClick;
            _statusOptions.Children.Add(button);
        }
    }

    private static Rect Place(Rect? anchor, Size viewport, double width, double height)
    {
        const double inset = 8;
        var x = anchor is { } cell ? cell.Right - width : viewport.Width - width - inset;
        var y = inset;
        if (anchor is { } target)
        {
            var below = viewport.Height - target.Bottom - inset;
            var above = target.Top - inset;
            y = below >= height + 5 || below >= above ? target.Bottom + 5 : target.Top - height - 5;
        }

        return new Rect(Math.Clamp(x, inset, Math.Max(inset, viewport.Width - width - inset)),
            Math.Clamp(y, inset, Math.Max(inset, viewport.Height - height - inset)), width, height);
    }

    private void AnimateTo(Frame target, int duration)
    {
        _from = _frame;
        _to = target;
        _started = Stopwatch.GetTimestamp();
        _duration = duration;
        if (duration == 0)
            Apply(target, clipContents: _contextStarted != 0);
        else
            _frames.Start();
    }

    private void Advance(long now)
    {
        var fraction = _duration == 0 ? 1 : Math.Min(1, Stopwatch.GetElapsedTime(_started, now).TotalMilliseconds / _duration);
        var progress = Ease(fraction);
        var a = _from.Bounds;
        var b = _to.Bounds;
        if (_contextStarted != 0)
        {
            var contextMs = Stopwatch.GetElapsedTime(_contextStarted, now).TotalMilliseconds;
            AdvanceContext(contextMs);
        }

        Apply(new Frame(
            new Rect(Mix(a.X, b.X, progress), Mix(a.Y, b.Y, progress),
                Mix(a.Width, b.Width, progress), Mix(a.Height, b.Height, progress)),
            Mix(_from.Open, _to.Open, progress), Mix(_from.Opacity, _to.Opacity, progress)),
            clipContents: fraction < 1 || _contextStarted != 0);

        if (fraction < 1 || _contextStarted != 0)
            return;

        _frames.Stop();
        if (_closing)
            HideSurface();
    }

    private void AdvanceContext(double elapsedMilliseconds)
    {
        var content = Ease(Math.Min(1, elapsedMilliseconds / 165));
        var mode = Ease(Math.Min(1, elapsedMilliseconds / 190));
        _contextOffset.X = Mix(14 * _contextDirection, 0, content);
        _editorContext.Opacity = Mix(0.32, 1, content);

        if (_outgoingContext.IsVisible)
        {
            _outgoingOffset.X = Mix(0, -14 * _contextDirection, content);
            _outgoingContext.Opacity = 1 - content;
            if (content >= 1)
                ReleaseOutgoingContext();
        }

        _indicatorPosition = Mix(_indicatorStart, _indicatorTarget, mode);
        _indicatorOffset.X = _indicatorPosition;
        if (mode >= 1)
            FinishContextTransition();
    }

    private void FinishContextTransition()
    {
        _contextStarted = 0;
        _contextOffset.X = 0;
        _editorContext.Opacity = 1;
        ReleaseOutgoingContext();
    }

    private void CaptureOutgoingContext()
    {
        ReleaseOutgoingContext();
        var bounds = _editorContext.Bounds;
        if (!_editorContext.IsEffectivelyVisible || bounds.Width < 1 || bounds.Height < 1)
            return;

        var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var size = PixelSize.FromSize(bounds.Size, scaling);
        RenderTargetBitmap? bitmap = null;
        try
        {
            bitmap = new RenderTargetBitmap(size, new Vector(96 * scaling, 96 * scaling));
            bitmap.Render(_editorContext);
            _outgoingContext.Source = bitmap;
            _outgoingContext.Opacity = 1;
            _outgoingOffset.X = 0;
            _outgoingContext.IsVisible = true;
        }
        catch (InvalidOperationException)
        {
            bitmap?.Dispose();
        }
        catch (NotSupportedException)
        {
            bitmap?.Dispose();
        }
    }

    private void ReleaseOutgoingContext()
    {
        var old = _outgoingContext.Source as RenderTargetBitmap;
        _outgoingContext.Source = null;
        _outgoingContext.IsVisible = false;
        _outgoingContext.Opacity = 1;
        _outgoingOffset.X = 0;
        old?.Dispose();
    }

    private static double Ease(double value) => 1 - Math.Pow(1 - value, 3);
    private static double Mix(double a, double b, double t) => a + (b - a) * t;

    private void Apply(Frame frame, bool clipContents)
    {
        _frame = frame;
        var r = frame.Bounds;
        Canvas.SetLeft(_surface, r.X);
        Canvas.SetTop(_surface, r.Y);
        _surface.Width = r.Width;
        _surface.Height = r.Height;
        _surface.CornerRadius = new CornerRadius(Mix(6, _corner, frame.Open));
        _surface.Opacity = frame.Opacity;
        if (_shadow is { } shadow)
        {
            var color = shadow.Color;
            shadow.Color = Color.FromArgb((byte)(color.A * frame.Open), color.R, color.G, color.B);
            _surface.BoxShadow = new BoxShadows(shadow);
        }

        Canvas.SetLeft(_contentFrame, r.X);
        Canvas.SetTop(_contentFrame, r.Y);
        // Avalonia synchronizes the clip when the Visual property changes.
        // Mutating the same geometry can leave the compositor on an older frame.
        _contentFrame.Clip = clipContents ? new RectangleGeometry(new Rect(r.Size)) : null;
        _contentFrame.Opacity = Math.Clamp((frame.Open - 0.12) / 0.88, 0, 1) * frame.Opacity;
    }

    private void FocusSoon(TaskListInlineEditor editor, Control? target, bool selectDuration = false)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(_editor, editor) || !ReferenceEquals(_owner?.InlineEditor, editor))
                return;
            if (target is not { IsEffectivelyVisible: true, IsEffectivelyEnabled: true })
                return;
            target.Focus(target == _recordList ? NavigationMethod.Unspecified : NavigationMethod.Tab);
            if (selectDuration)
                _durationInput.SelectAll();
        }, DispatcherPriority.Loaded);
    }

    internal void CloseCalendar(bool restoreFocus = false)
    {
        if (!_calendar.IsOpen)
            return;
        _calendar.Close();
        if (restoreFocus)
            _calendarButton.Focus(NavigationMethod.Tab);
    }

    internal void Reset()
    {
        _frames.Stop();
        CloseCalendar();
        _owner = null;
        _editor = null;
        HideSurface();
    }

    private void HideSurface()
    {
        _closing = false;
        FinishContextTransition();
        _contentFrame.Clip = null;
        _contentFrame.IsVisible = false;
        _surface.IsVisible = false;
        _surface.ClearValue(Border.CornerRadiusProperty);
        _surface.ClearValue(Border.BoxShadowProperty);
        _recordForm.DataContext = null;
    }

    private void OnEditorKey(object? sender, KeyEventArgs e)
    {
        if (_editor is not { } editor || _owner is null || e.Handled)
            return;

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (_calendar.IsOpen)
            {
                CloseCalendar(restoreFocus: true);
            }
            else if (editor.PendingAction is not null)
                _owner.ResolveInlineDiscard(false);
            else
                _owner.CloseInline();
        }
        else if (ReferenceEquals(e.Source, _recordList) &&
                 (e.Key == Key.Down || e.Key == Key.Tab && !e.KeyModifiers.HasFlag(KeyModifiers.Shift)))
        {
            var firstRecord = _recordList.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(button => button.Classes.Contains("record-option"));
            e.Handled = firstRecord?.Focus(e.Key == Key.Tab ? NavigationMethod.Tab : NavigationMethod.Directional) == true;
        }
        else if (editor.Field == TaskInlineField.Status && !editor.IsSaving &&
                 e.Key is Key.Up or Key.Down or Key.Home or Key.End)
        {
            var options = _statusOptions.Children.OfType<Button>().ToArray();
            if (options.Length == 0)
                return;

            var current = Array.FindIndex(options, option => option.IsFocused);
            var index = e.Key switch
            {
                Key.Home => 0,
                Key.End => options.Length - 1,
                Key.Up => current < 0 ? options.Length - 1 : Math.Max(0, current - 1),
                _ => Math.Min(options.Length - 1, current + 1)
            };
            options[index].Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && editor.IsForm && editor.PendingAction is null &&
                 e.Source is not Button &&
                 (e.Source is not TextBox { AcceptsReturn: true } ||
                  (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0))
        {
            e.Handled = true;
            _ = RunEditorActionAsync(_owner.SaveInlineTimeAsync);
        }
    }

    private void OnCalendarClick(object? sender, RoutedEventArgs e)
    {
        if (_calendar.IsOpen)
        {
            CloseCalendar();
            return;
        }
        if (_owner is null || _editor is not { } editor)
            return;

        var selected = ReadCalendarDate(editor);
        _calendar.Open(_dateSegment, selected ?? DateTime.Today, selected, _owner.CalendarCulture,
            PlacementMode.BottomEdgeAlignedRight);
    }

    private DateTime? ReadCalendarDate(TaskListInlineEditor editor) =>
        _owner is not null &&
        TaskTimeDateInput.TryParse(editor.DateInput.Trim(), _owner.CalendarCulture, out var date) && date != default
            ? date.ToDateTime(TimeOnly.MinValue)
            : null;

    private void OnStatusClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Guid id } && _owner is { } owner)
            _ = RunEditorActionAsync(() => owner.SaveInlineStatusAsync(id));
    }

    private void OnRecordsMode(object? sender, RoutedEventArgs e)
    {
        if (_editor is not { IsNew: true } editor)
            return;
        if (editor.Records.Count > 1)
            _owner?.SwitchInlineRecord(null, showRecords: true);
        else if (editor.Records.Count == 1)
            _owner?.SwitchInlineRecord(editor.Records[0]);
    }

    private void OnBackToRecords(object? sender, RoutedEventArgs e) => _owner?.SwitchInlineRecord(null, showRecords: true);
    private void OnNewMode(object? sender, RoutedEventArgs e)
    {
        if (_editor is { IsNew: false })
            _owner?.SwitchInlineRecord(null);
    }

    private void OnRecordClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: TaskInlineDisplayRecord item })
            _owner?.SwitchInlineRecord(item.Record);
    }

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        if (_owner is { } owner)
            _ = RunEditorActionAsync(owner.SaveInlineTimeAsync);
    }

    private void OnRetryLoad(object? sender, RoutedEventArgs e)
    {
        if (_owner is { } owner)
            _ = RunEditorActionAsync(owner.RetryInlineLoadAsync);
    }

    private static async Task RunEditorActionAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception error)
        {
            // Expected storage failures are already presented by the view model.
            Trace.TraceError("Daycord: inline editor action failed ({0}).", error.GetType().Name);
        }
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => _owner?.CloseInline();
    private void OnKeep(object? sender, RoutedEventArgs e) => _owner?.ResolveInlineDiscard(false);
    private void OnDiscard(object? sender, RoutedEventArgs e) => _owner?.ResolveInlineDiscard(true);
}
