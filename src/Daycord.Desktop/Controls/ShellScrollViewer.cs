using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Daycord.Desktop.Controls;

public sealed class ShellScrollViewer : ScrollViewer
{
    protected override Type StyleKeyOverride => typeof(ScrollViewer);

    public ShellScrollViewer()
    {
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (e.GetPosition(this).Y < ApplicationShellSurface.WorkspaceTop)
                e.Handled = true;
        }, RoutingStrategies.Tunnel);
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        if (e.Source is not Control target || ReferenceEquals(target, this))
            return;

        // The built-in scroll target includes the part behind the header.
        // Let its bring-into-view finish, then keep the focused control below it.
        Dispatcher.UIThread.Post(() =>
        {
            if (!target.IsFocused || target.TranslatePoint(default, this) is not { } origin ||
                origin.Y >= ApplicationShellSurface.WorkspaceTop)
            {
                return;
            }

            var offset = Offset;
            var overhang = ApplicationShellSurface.WorkspaceTop - origin.Y;
            Offset = new Vector(offset.X, Math.Max(0, offset.Y - overhang));
        }, DispatcherPriority.Loaded);
    }
}
