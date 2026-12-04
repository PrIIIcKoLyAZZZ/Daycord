using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Daycord.Desktop.Controls;

public sealed class ApplicationShellSurface : Control
{
    public const double NavigationWidth = 200;
    public const double HeaderHeight = 52;
    public const double WorkspaceTop = HeaderHeight + 12;
    private const double InsideRadius = 20;

    public static GridLength NavigationColumn { get; } = new(NavigationWidth);
    public static GridLength HeaderRow { get; } = new(HeaderHeight);
    public static Thickness ScrollViewportMargin { get; } = new(12, 0, 0, 0);
    public static Thickness InsetWorkspaceMargin { get; } = new(ScrollViewportMargin.Left, WorkspaceTop, 0, 0);

    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<ApplicationShellSurface, IBrush?>(nameof(Fill));

    private Size _surfaceSize;
    private Geometry? _outline;

    static ApplicationShellSurface() => AffectsRender<ApplicationShellSurface>(FillProperty);

    public IBrush? Fill
    {
        get => GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (_surfaceSize != finalSize)
        {
            _surfaceSize = finalSize;
            _outline = CreateOutline(finalSize);
            InvalidateVisual();
        }

        return finalSize;
    }

    private static Geometry? CreateOutline(Size size)
    {
        if (size.Width <= 0 || size.Height <= 0)
            return null;

        if (size.Width <= NavigationWidth || size.Height <= HeaderHeight)
            return new RectangleGeometry(new Rect(size));

        var radius = Math.Min(InsideRadius,
            Math.Min(size.Width - NavigationWidth, size.Height - HeaderHeight));
        var outline = new StreamGeometry();
        using var path = outline.Open();

        path.BeginFigure(default, isFilled: true);
        path.LineTo(new Point(size.Width, 0));
        path.LineTo(new Point(size.Width, HeaderHeight));
        path.LineTo(new Point(NavigationWidth + radius, HeaderHeight));
        path.ArcTo(new Point(NavigationWidth, HeaderHeight + radius), new Size(radius, radius), 0,
            false, SweepDirection.CounterClockwise);
        path.LineTo(new Point(NavigationWidth, size.Height));
        path.LineTo(new Point(0, size.Height));
        path.EndFigure(isClosed: true);

        return outline;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (_outline is not null)
            context.DrawGeometry(Fill, null, _outline);
    }
}
