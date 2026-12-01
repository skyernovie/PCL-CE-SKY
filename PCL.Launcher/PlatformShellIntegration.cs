using Avalonia;
using Avalonia.Controls;

namespace PCL;

internal interface IPlatformShellIntegration
{
    /// <summary>主窗口的打开 / 关闭动画是否由系统原生播放。</summary>
    bool UsesNativeWindowAnimation => false;

    void OnFrameworkInitialized(Application application);
    void OnWindowCreating(Window window) { }
    void OnWindowCreated(Window window);
}

internal sealed class WindowsShellIntegration : IPlatformShellIntegration
{
    public void OnFrameworkInitialized(Application application)
    {
    }

    public void OnWindowCreated(Window window)
    {
    }
}
