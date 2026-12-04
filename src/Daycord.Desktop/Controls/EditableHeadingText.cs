using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Daycord.Desktop.Controls;

public sealed class EditableHeadingText : TextBlock
{
    public static readonly StyledProperty<IBrush?> UnderlineBrushProperty =
        AvaloniaProperty.Register<EditableHeadingText, IBrush?>(nameof(UnderlineBrush));

    public static readonly StyledProperty<IBrush?> ActiveUnderlineBrushProperty =
        AvaloniaProperty.Register<EditableHeadingText, IBrush?>(nameof(ActiveUnderlineBrush));

    public static readonly StyledProperty<double> UnderlineProgressProperty =
        AvaloniaProperty.Register<EditableHeadingText, double>(nameof(UnderlineProgress));

    private static readonly DashStyle UnderlineDashes = new([2, 3], 0);

    static EditableHeadingText() => AffectsRender<EditableHeadingText>(
        UnderlineBrushProperty, ActiveUnderlineBrushProperty, UnderlineProgressProperty);

    public IBrush? UnderlineBrush
    {
        get => GetValue(UnderlineBrushProperty);
        set => SetValue(UnderlineBrushProperty, value);
    }

    public IBrush? ActiveUnderlineBrush
    {
        get => GetValue(ActiveUnderlineBrushProperty);
        set => SetValue(ActiveUnderlineBrushProperty, value);
    }

    public double UnderlineProgress
    {
        get => GetValue(UnderlineProgressProperty);
        set => SetValue(UnderlineProgressProperty, value);
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        base.RenderTextLayout(context, origin);

        // The laid-out line already includes ellipsis when the heading is trimmed.
        if (TextLayout.TextLines.Count == 0)
            return;

        var line = TextLayout.TextLines[0];
        var start = new Point(origin.X + line.Start, origin.Y + line.Height + 1.5);
        var width = Math.Min(line.Width, Bounds.Width - start.X - Padding.Right);
        if (width <= 0)
            return;

        var end = start + new Vector(width, 0);

        var progress = Math.Clamp(UnderlineProgress, 0, 1);
        if (progress < 1 && UnderlineBrush is { } idle)
        {
            using var opacity = context.PushOpacity(1 - progress);
            context.DrawLine(new Pen(idle, 1, UnderlineDashes), start, end);
        }

        if (progress > 0 && ActiveUnderlineBrush is { } active)
        {
            using var opacity = context.PushOpacity(progress);
            context.DrawLine(new Pen(active, 1), start, end);
        }
    }
}
