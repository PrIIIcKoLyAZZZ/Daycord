using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Daycord.Desktop.Controls;

public sealed class SidebarLoadingIndicator : Control
{
    public static readonly StyledProperty<bool> IsLoadingProperty =
        AvaloniaProperty.Register<SidebarLoadingIndicator, bool>(nameof(IsLoading));

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<SidebarLoadingIndicator, IBrush?>(nameof(TrackBrush));

    public static readonly StyledProperty<Color> PulseColorProperty =
        AvaloniaProperty.Register<SidebarLoadingIndicator, Color>(nameof(PulseColor), Colors.Transparent);

    private static readonly TimeSpan StartDelay = TimeSpan.FromMilliseconds(200);
    private const double PassSeconds = 1.1;
    private const double FadeSeconds = 0.16;

    private readonly DispatcherTimer _frames = new(DispatcherPriority.Render)
    {
        Interval = TimeSpan.FromMilliseconds(16)
    };

    private readonly LinearGradientBrush _pulse = new()
    {
        StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
        GradientStops =
        [
            new GradientStop(Colors.Transparent, 0),
            new GradientStop(Colors.Transparent, 0.5),
            new GradientStop(Colors.Transparent, 1)
        ]
    };

    private IDisposable? _pendingStart;
    private TopLevel? _topLevel;
    private bool _attached;
    private bool _updateQueued;
    private bool _showPulse;
    private long _lastFrame;
    private double _phase;
    private double _opacity;

    static SidebarLoadingIndicator() =>
        AffectsRender<SidebarLoadingIndicator>(TrackBrushProperty, PulseColorProperty);

    public SidebarLoadingIndicator() => _frames.Tick += OnFrame;

    public bool IsLoading
    {
        get => GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public Color PulseColor
    {
        get => GetValue(PulseColorProperty);
        set => SetValue(PulseColorProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null)
            _topLevel.PropertyChanged += OnTopLevelPropertyChanged;
        UpdateLoading();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        if (_topLevel is not null)
            _topLevel.PropertyChanged -= OnTopLevelPropertyChanged;
        _topLevel = null;
        Stop();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IsLoadingProperty || change.Property == IsVisibleProperty)
            QueueUpdate();
        else if (change.Property == PulseColorProperty)
        {
            var transparent = new Color(0, PulseColor.R, PulseColor.G, PulseColor.B);
            _pulse.GradientStops[0].Color = transparent;
            _pulse.GradientStops[1].Color = PulseColor;
            _pulse.GradientStops[2].Color = transparent;
        }
    }

    private bool CanAnimate =>
        _attached && IsEffectivelyVisible && _topLevel is not Window { WindowState: WindowState.Minimized };

    private void OnTopLevelPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty || e.Property == Window.WindowStateProperty)
            QueueUpdate();
    }

    private void QueueUpdate()
    {
        if (!_attached || _updateQueued)
            return;

        // Navigation and consecutive reads can publish several states in one dispatch.
        _updateQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _updateQueued = false;
            UpdateLoading();
        }, DispatcherPriority.Input);
    }

    private void UpdateLoading()
    {
        if (!CanAnimate)
        {
            Stop();
            return;
        }

        if (!IsLoading)
        {
            CancelStart();
            _showPulse = false;
            return;
        }

        if (_frames.IsEnabled)
        {
            // Keep the pass and reverse the fade from its current opacity.
            _showPulse = true;
            return;
        }

        _pendingStart ??= DispatcherTimer.RunOnce(() =>
        {
            _pendingStart = null;
            if (!CanAnimate || !IsLoading)
                return;

            _showPulse = true;
            _lastFrame = Stopwatch.GetTimestamp();
            _frames.Start();
        }, StartDelay, DispatcherPriority.Input);
    }

    private void CancelStart()
    {
        _pendingStart?.Dispose();
        _pendingStart = null;
    }

    private void Stop()
    {
        CancelStart();
        _frames.Stop();
        _showPulse = false;
        _phase = 0;
        _opacity = 0;
        InvalidateVisual();
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        if (!CanAnimate)
        {
            Stop();
            return;
        }

        var now = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(_lastFrame, now).TotalSeconds;
        _lastFrame = now;
        _phase = (_phase + elapsed / PassSeconds) % 1;
        var fadeStep = elapsed / FadeSeconds;
        _opacity = Math.Clamp(_opacity + (_showPulse ? fadeStep : -fadeStep), 0, 1);

        if (!_showPulse && _opacity == 0)
            Stop();
        else
            InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var track = new RoundedRect(new Rect(Bounds.Size), 2);
        context.DrawRectangle(TrackBrush, null, track);
        if (_opacity == 0)
            return;

        var pulseWidth = Bounds.Width * 0.4;
        var x = (Bounds.Width + pulseWidth) * _phase - pulseWidth;
        using var clip = context.PushClip(track);
        using var opacity = context.PushOpacity(_opacity);
        context.DrawRectangle(_pulse, null, new Rect(x, 0, pulseWidth, Bounds.Height));
    }
}
