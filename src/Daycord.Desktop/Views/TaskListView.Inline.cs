using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Daycord.Desktop.ViewModels;

namespace Daycord.Desktop.Views;

public partial class TaskListView
{
    private TopLevel? _inlineTopLevel;
    private Button? _inlineAnchorButton;
    private (Guid TaskId, TaskInlineField Field)? _shownInline;
    private Rect? _inlineAnchorBounds;
    private ((Guid TaskId, TaskInlineField Field) Key, Rect Bounds)? _closingInline;
    private (Guid TaskId, TaskInlineField Field)? _focusAfterInlineRefresh;
    private Size _inlineHostSize;
    private bool _inlineLayoutPending;
    private bool _skipInlineReturnFocus;
    private List<(Guid Id, double Top)>? _visibleRowsBeforeInlineChange;
    private Vector _scrollBeforeInlineChange;

    private void ConnectInline(TaskListViewModel viewModel)
    {
        viewModel.InlineChanged += OnInlineChanged;
        viewModel.InlineRowsChanging += CaptureInlineScroll;
        viewModel.InlineRowsChanged += RestoreInlineScroll;
        viewModel.InlineRefreshCompleted += OnInlineRefreshCompleted;
        LayoutUpdated += OnInlineLayoutUpdated;
        _inlineTopLevel = TopLevel.GetTopLevel(this);
        _inlineTopLevel?.AddHandler(PointerPressedEvent, OnOutsideInlinePointer, RoutingStrategies.Tunnel);
        OnInlineChanged();
    }

    private void DisconnectInline(TaskListViewModel viewModel)
    {
        viewModel.InlineChanged -= OnInlineChanged;
        viewModel.InlineRowsChanging -= CaptureInlineScroll;
        viewModel.InlineRowsChanged -= RestoreInlineScroll;
        viewModel.InlineRefreshCompleted -= OnInlineRefreshCompleted;
        LayoutUpdated -= OnInlineLayoutUpdated;
        _inlineTopLevel?.RemoveHandler(PointerPressedEvent, OnOutsideInlinePointer);
        _inlineTopLevel = null;
        SetAnchorClasses(null, false);
        _shownInline = null;
        _closingInline = null;
        _focusAfterInlineRefresh = null;
        _inlineAnchorBounds = null;
        _inlineHost.Reset();
        viewModel.CloseInline();
    }

    private static Button? FindInlineCell(object? source) => source is Visual visual
        ? visual.GetVisualAncestors().Prepend(visual).OfType<Button>()
            .FirstOrDefault(button => button.Classes.Contains("inline-cell"))
        : null;

    private static bool TryGetInlineField(Button button, out TaskInlineField field) =>
        Enum.TryParse(button.Tag as string, out field);

    private void OnInlineCellClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: TaskListRowViewModel row } button ||
            !TryGetInlineField(button, out var field) ||
            _loadedViewModel is not { } viewModel || _deleteConfirmationOverlay.IsVisible)
            return;

        e.Handled = true;
        _calendar.Close();
        viewModel.RequestInline(row, field);
    }

    private void OnOutsideInlinePointer(object? sender, PointerPressedEventArgs e)
    {
        if (_loadedViewModel is not { InlineEditor: { } editor } viewModel ||
            _inlineHost.ContainsInput(e.Source) || _inlineHost.CalendarOpen)
            return;

        if (editor.IsSaving || editor.PendingAction is not null)
        {
            e.Handled = true;
            return;
        }

        if (!editor.IsDirty && FindInlineCell(e.Source) is null)
        {
            _skipInlineReturnFocus = true;
            viewModel.CloseInline();
            _skipInlineReturnFocus = false;
        }
    }

    private void OnInlineChanged()
    {
        if (_loadedViewModel is not { } viewModel || !_isAttached)
            return;

        if (viewModel.InlineEditor is not { } editor)
        {
            if (_shownInline is not { } closed)
                return;
            var anchor = FindRealizedCell(closed);
            var bounds = GetInlineAnchor(anchor);
            _shownInline = null;
            SetAnchorClasses(null, false);
            _inlineHost.RenderEditor(viewModel, bounds);
            _closingInline = bounds is Rect target ? (closed, target) : null;
            if (!_skipInlineReturnFocus)
            {
                if (viewModel.IsInlineRefreshing)
                    _focusAfterInlineRefresh = closed;
                else
                    QueueInlineFocus(viewModel, closed);
            }
            return;
        }

        _closingInline = null;
        _shownInline = (editor.Row.Id, editor.Field);
        UpdateInlinePlacement(viewModel, editor);
    }

    private void OnInlineLayoutUpdated(object? sender, EventArgs e)
    {
        if (_inlineLayoutPending || (_shownInline is null && _closingInline is null))
            return;

        _inlineLayoutPending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _inlineLayoutPending = false;
            if (_closingInline is { } closing)
            {
                if (!_inlineHost.IsClosing)
                    _closingInline = null;
                else if (GetInlineAnchor(FindRealizedCell(closing.Key)) != closing.Bounds)
                {
                    _inlineHost.FadeClosingSurface();
                    _closingInline = null;
                }
            }
            if (_loadedViewModel is not { InlineEditor: { } editor } viewModel || _shownInline is not { } key)
                return;

            var anchor = FindRealizedCell(key);
            var bounds = GetInlineAnchor(anchor);
            var sizeChanged = _inlineHost.Bounds.Size != _inlineHostSize;
            if (!sizeChanged && bounds == _inlineAnchorBounds &&
                ReferenceEquals(bounds.HasValue ? anchor : null, _inlineAnchorButton))
                return;

            if (bounds is null && _inlineAnchorBounds.HasValue && !editor.IsDirty &&
                !editor.IsSaving && editor.PendingAction is null)
            {
                viewModel.CloseInline();
                return;
            }

            if (bounds != _inlineAnchorBounds && _inlineHost.CalendarOpen)
                _inlineHost.CloseCalendar(restoreFocus: true);
            UpdateInlinePlacement(viewModel, editor);
        }, DispatcherPriority.Loaded);
    }

    private void UpdateInlinePlacement(TaskListViewModel viewModel, TaskListInlineEditor editor)
    {
        var anchor = FindRealizedCell((editor.Row.Id, editor.Field));
        _inlineAnchorBounds = GetInlineAnchor(anchor);
        _inlineHostSize = _inlineHost.Bounds.Size;
        SetAnchorClasses(_inlineAnchorBounds.HasValue ? anchor : null, editor.IsSaving);
        _inlineHost.RenderEditor(viewModel, _inlineAnchorBounds);
    }

    private Button? FindRealizedCell((Guid TaskId, TaskInlineField Field) key)
    {
        if (_loadedViewModel is not { } viewModel)
            return null;

        if (_inlineAnchorButton is { DataContext: TaskListRowViewModel current } old &&
            current.Id == key.TaskId && TryGetInlineField(old, out var oldField) && oldField == key.Field &&
            TopLevel.GetTopLevel(old) is not null)
            return old;

        var row = viewModel.InlineEditor?.Row is { } activeRow && activeRow.Id == key.TaskId
            ? activeRow
            : viewModel.Items.FirstOrDefault(item => item.Id == key.TaskId);
        if (row is null || _taskTable.ContainerFromItem(row) is not ListBoxItem container)
            return null;

        return container.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(button => ReferenceEquals(button.DataContext, row) &&
                button.Classes.Contains("inline-cell") && TryGetInlineField(button, out var field) && field == key.Field);
    }

    private Rect? GetInlineAnchor(Button? button)
    {
        if (button is null || !button.IsEffectivelyVisible ||
            button.TranslatePoint(default, _inlineHost) is not Point origin ||
            _taskTable.TranslatePoint(default, _inlineHost) is not Point tableOrigin ||
            _tableScroller.TranslatePoint(default, _inlineHost) is not Point scrollerOrigin)
            return null;

        var bounds = new Rect(origin, button.Bounds.Size);
        var clipped = bounds.Intersect(new Rect(tableOrigin, _taskTable.Bounds.Size))
            .Intersect(new Rect(scrollerOrigin, _tableScroller.Bounds.Size))
            .Intersect(new Rect(_inlineHost.Bounds.Size));
        return clipped.Width >= 12 && clipped.Height >= 10 ? clipped : null;
    }

    private void SetAnchorClasses(Button? anchor, bool busy)
    {
        if (!ReferenceEquals(_inlineAnchorButton, anchor) && _inlineAnchorButton is { } previous)
        {
            previous.Classes.Remove("inline-open");
            previous.Classes.Remove("inline-busy");
        }

        _inlineAnchorButton = anchor;
        if (anchor is not null)
        {
            anchor.Classes.Set("inline-open", true);
            anchor.Classes.Set("inline-busy", busy);
        }
    }

    private void OnInlineRefreshCompleted()
    {
        if (_loadedViewModel is { } viewModel && _focusAfterInlineRefresh is { } key)
            QueueInlineFocus(viewModel, key);
        _focusAfterInlineRefresh = null;
    }

    private void QueueInlineFocus(TaskListViewModel viewModel, (Guid TaskId, TaskInlineField Field) key) =>
        Dispatcher.UIThread.Post(() => RestoreInlineFocus(viewModel, key), DispatcherPriority.Background);

    private void RestoreInlineFocus(TaskListViewModel viewModel, (Guid TaskId, TaskInlineField Field) key)
    {
        if (!_isAttached || !ReferenceEquals(_loadedViewModel, viewModel) || viewModel.InlineEditor is not null)
            return;
        var current = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (current is Control control && control.IsEffectivelyVisible && !_inlineHost.ContainsInput(control) &&
            !IsFromTaskTable(control))
            return;

        var cell = FindRealizedCell(key);
        if (GetInlineAnchor(cell) is null || cell?.Focus(NavigationMethod.Tab) != true)
            _taskTable.Focus(NavigationMethod.Tab);
    }

    private void CaptureInlineScroll()
    {
        _scrollBeforeInlineChange = new Vector(_tableScroller.Offset.X, 0);
        if (FindTableVerticalScroller() is not { } scroller)
            return;

        _scrollBeforeInlineChange = new Vector(_tableScroller.Offset.X, scroller.Offset.Y);
        _visibleRowsBeforeInlineChange = _taskTable.GetVisualDescendants().OfType<ListBoxItem>()
            .Where(item => item.DataContext is TaskListRowViewModel)
            .Select(item => (Item: item, Point: item.TranslatePoint(default, scroller)))
            .Where(row => row.Point is Point point && point.Y < scroller.Viewport.Height &&
                          point.Y + row.Item.Bounds.Height > 0)
            .OrderBy(row => row.Point!.Value.Y)
            .Select(row => (((TaskListRowViewModel)row.Item.DataContext!).Id, row.Point!.Value.Y))
            .ToList();
    }

    private void RestoreInlineScroll()
    {
        var visible = _visibleRowsBeforeInlineChange;
        var offset = _scrollBeforeInlineChange;
        _visibleRowsBeforeInlineChange = null;
        Dispatcher.UIThread.Post(() =>
        {
            if (!_isAttached || _loadedViewModel is not { } viewModel || FindTableVerticalScroller() is not { } scroller)
                return;

            var y = offset.Y;
            if (visible is not null)
            {
                foreach (var (id, originalTop) in visible)
                {
                    var row = viewModel.Items.FirstOrDefault(item => item.Id == id);
                    if (row is not null && _taskTable.ContainerFromItem(row) is ListBoxItem now &&
                        now.TranslatePoint(default, scroller) is Point position)
                    {
                        y = scroller.Offset.Y + position.Y - originalTop;
                        break;
                    }
                }
            }

            _tableScroller.Offset = new Vector(offset.X, _tableScroller.Offset.Y);
            scroller.Offset = new Vector(scroller.Offset.X, y);
        }, DispatcherPriority.Loaded);
    }
}
