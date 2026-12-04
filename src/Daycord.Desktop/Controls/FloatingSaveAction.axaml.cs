using System.Windows.Input;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;

namespace Daycord.Desktop.Controls;

// Avalonia emits the other declaration during the build.
// ReSharper disable once PartialTypeWithSinglePart
public sealed partial class FloatingSaveAction : UserControl
{
    public static readonly StyledProperty<bool> ShowActionProperty =
        AvaloniaProperty.Register<FloatingSaveAction, bool>(nameof(ShowAction));

    public static readonly StyledProperty<bool> AnimateSlideProperty =
        AvaloniaProperty.Register<FloatingSaveAction, bool>(nameof(AnimateSlide), true);

    public static readonly StyledProperty<object?> ActionContentProperty =
        AvaloniaProperty.Register<FloatingSaveAction, object?>(nameof(ActionContent));

    public static readonly StyledProperty<object?> StatusContentProperty =
        AvaloniaProperty.Register<FloatingSaveAction, object?>(nameof(StatusContent));

    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<FloatingSaveAction, ICommand?>(nameof(Command));

    public static readonly StyledProperty<Control?> FocusReturnTargetProperty =
        AvaloniaProperty.Register<FloatingSaveAction, Control?>(nameof(FocusReturnTarget));

    private static readonly TimeSpan SlideDuration = TimeSpan.FromMilliseconds(220);
    private const double MinimumHiddenOffset = 112;

    private readonly TranslateTransform _slide = new(0, MinimumHiddenOffset);
    private readonly Transitions _slideTransitions =
    [
        new DoubleTransition
        {
            Property = TranslateTransform.YProperty,
            Duration = SlideDuration,
            Easing = new CubicEaseOut()
        }
    ];

    private readonly Grid _dock;
    private readonly Button _actionButton;
    private bool _attached;
    private IDisposable? _pendingHide;
    private DispatcherOperation? _pendingFocusReturn;

    public FloatingSaveAction()
    {
        AvaloniaXamlLoader.Load(this);
        _dock = this.FindControl<Grid>("Dock")
            ?? throw new InvalidOperationException("FloatingSaveAction is missing its dock.");
        _actionButton = this.FindControl<Button>("ActionButton")
            ?? throw new InvalidOperationException("FloatingSaveAction is missing its action button.");
        _dock.RenderTransform = _slide;
    }

    public bool ShowAction
    {
        get => GetValue(ShowActionProperty);
        set => SetValue(ShowActionProperty, value);
    }

    public bool AnimateSlide
    {
        get => GetValue(AnimateSlideProperty);
        set => SetValue(AnimateSlideProperty, value);
    }

    public object? ActionContent
    {
        get => GetValue(ActionContentProperty);
        set => SetValue(ActionContentProperty, value);
    }

    public object? StatusContent
    {
        get => GetValue(StatusContentProperty);
        set => SetValue(StatusContentProperty, value);
    }

    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public Control? FocusReturnTarget
    {
        get => GetValue(FocusReturnTargetProperty);
        set => SetValue(FocusReturnTargetProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        UpdateAction();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        CancelPendingUpdates();
        SetInteractive(false);
        _slide.Transitions = null;
        _slide.Y = MinimumHiddenOffset;
        _dock.IsVisible = false;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_attached && (change.Property == ShowActionProperty || change.Property == AnimateSlideProperty))
            UpdateAction();
    }

    private void UpdateAction()
    {
        var show = ShowAction;
        var hadFocus = _actionButton.IsFocused;
        CancelPendingUpdates();
        SetInteractive(show);

        if (show)
            _dock.IsVisible = true;
        else if (hadFocus)
            ReturnFocusAfterLayout();

        if (!_dock.IsVisible)
            return;

        // Keep the same transition installed so Avalonia reverses from the current offset.
        _slide.Transitions = AnimateSlide ? _slideTransitions : null;
        _slide.Y = show ? 0 : Math.Max(MinimumHiddenOffset, _dock.Bounds.Height + Margin.Bottom);

        if (show)
            return;

        if (!AnimateSlide)
        {
            _dock.IsVisible = false;
            return;
        }

        _pendingHide = DispatcherTimer.RunOnce(() =>
        {
            _pendingHide = null;
            if (_attached && !ShowAction)
                _dock.IsVisible = false;
        }, SlideDuration, DispatcherPriority.Render);
    }

    private void SetInteractive(bool enabled)
    {
        _actionButton.IsTabStop = enabled;
        _actionButton.Focusable = enabled;
        _actionButton.IsEnabled = enabled;
        _dock.IsHitTestVisible = enabled;
    }

    private void ReturnFocusAfterLayout()
    {
        _pendingFocusReturn = Dispatcher.UIThread.InvokeAsync(() =>
        {
            _pendingFocusReturn = null;
            if (!_attached || ShowAction || FocusReturnTarget is not { } target)
                return;

            var focused = TopLevel.GetTopLevel(this)?.FocusManager.GetFocusedElement();
            if (focused is null || ReferenceEquals(focused, _actionButton))
                target.Focus();
        }, DispatcherPriority.Loaded);
    }

    private void CancelPendingUpdates()
    {
        _pendingHide?.Dispose();
        _pendingHide = null;
        _pendingFocusReturn?.Abort();
        _pendingFocusReturn = null;
    }
}
