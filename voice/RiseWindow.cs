using System.Windows;

internal static class RiseWindow
{
    public static void Attach(Window window)
    {
        var surface = (FrameworkElement)window.Content;
        bool closing = false;
        bool finished = false;
        surface.Opacity = 0;
        window.Loaded += (sender, args) => {
            if (!closing) Rise.Open(surface, true);
        };
        window.Closing += (sender, args) => {
            if (finished || !window.IsVisible || window.WindowState == WindowState.Minimized) return;
            args.Cancel = true;
            if (closing) return;
            closing = true;
            Rise.Close(surface, true, () => {
                finished = true;
                window.Close();
            });
        };
    }
}
