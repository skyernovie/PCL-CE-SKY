using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace PCL;

internal interface IPlatformShellIntegration
{
    /// <summary>主窗口的打开 / 关闭动画是否由系统原生播放。</summary>
    bool UsesNativeWindowAnimation => false;

    void OnFrameworkInitialized(Application application);
    void OnWindowCreating(Window window) { }
    void OnWindowCreated(Window window);

    void BeginMoveDrag(Window window, PointerPressedEventArgs e)
    {
        window.BeginMoveDrag(e);
    }
}

internal sealed class WindowsShellIntegration : IPlatformShellIntegration
{
    public void OnFrameworkInitialized(Application application)
    {
    }

    public void OnWindowCreated(Window window)
    {
    }

    public void BeginMoveDrag(Window window, PointerPressedEventArgs e)
    {
        // KWin 会忽略 CanMaximize。原生拖动期间固定窗口尺寸，避免拖到顶边时触发最大化。
        var min = new Size(window.MinWidth, window.MinHeight);
        var max = new Size(window.MaxWidth, window.MaxHeight);
        var size = window.ClientSize;
        window.MaxWidth = window.MinWidth = size.Width;
        window.MaxHeight = window.MinHeight = size.Height;
        window.PointerEntered += Restore;
        window.PointerReleased += Restore;
        window.Deactivated += Restore;
        try
        {
            window.BeginMoveDrag(e);
        }
        catch
        {
            Restore(window, EventArgs.Empty);
            throw;
        }

        return;

        void Restore(object? sender, EventArgs args)
        {
            window.PointerEntered -= Restore;
            window.PointerReleased -= Restore;
            window.Deactivated -= Restore;
            window.MinWidth = min.Width;
            window.MinHeight = min.Height;
            window.MaxWidth = max.Width;
            window.MaxHeight = max.Height;
        }
    }
}
