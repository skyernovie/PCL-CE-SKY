using Avalonia;
using PCL.Core.Platform;

namespace PCL;

/// <summary>平台启动组合根。本分支只支持 Windows。</summary>
internal static class PlatformStartup
{
    private static readonly IPlatformStartup Current = new WindowsPlatformStartup();
    private static bool _initialized;

    public static IPlatformShellIntegration Shell => Current.Shell;
    public static bool IsMacOS => OperatingSystem.IsMacOS();
    public static bool IsWindows => OperatingSystem.IsWindows();
    public static bool IsLinux => OperatingSystem.IsLinux();

    public static void Initialize(PlatformKind kind, string[] args)
    {
        if (kind != PlatformKind.Windows)
            throw new PlatformNotSupportedException("当前操作系统不受 PCL-CE-SKY 支持，本分支仅支持 Windows。");

        if (_initialized) return;
        _initialized = true;
        Current.Initialize(args);
    }

    public static AppBuilder Configure(PlatformKind kind)
    {
        if (kind != PlatformKind.Windows)
            throw new PlatformNotSupportedException("当前操作系统不受 PCL-CE-SKY 支持，本分支仅支持 Windows。");

        return Current.Configure();
    }
}

internal interface IPlatformStartup
{
    IPlatformShellIntegration Shell { get; }
    void Initialize(string[] args);
    AppBuilder Configure();
}
