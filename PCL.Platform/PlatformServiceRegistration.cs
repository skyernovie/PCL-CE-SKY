using Microsoft.Extensions.DependencyInjection;
using PCL.Core.Platform;

namespace PCL.Platform;

/// <summary>按平台注册 OS 原生服务。本分支只支持 Windows。</summary>
public static class PlatformServiceRegistration
{
    public static IServiceCollection AddPlatformServices(
        this IServiceCollection services,
        PlatformKind kind)
    {
        if (kind != PlatformKind.Windows) throw _Throw(kind);

        services.AddSingleton<IExternalCommandRunner, ExternalCommandRunner>();
        services.AddSingleton<IElevationService, PlatformElevationService>();
        services.AddSingleton<IProcessLauncher, PlatformProcessLauncher>();
        services.AddSingleton<IPlatformFontProvider, WindowsFontProvider>();

        services.AddSingleton<ISystemProxyProvider, WindowsSystemProxyProvider>();
        services.AddSingleton<IWindowInterop, WindowsWindowInterop>();
        services.AddSingleton<IShortcutService, WindowsShortcutService>();
        services.AddSingleton<IJavaPlatformInfo, WindowsJavaPlatformInfo>();
        services.AddSingleton<IProcessCleanupService, WindowsProcessCleanupService>();
        services.AddSingleton<IGpuPreferenceService, WindowsGpuPreferenceService>();
        services.AddSingleton<IScrollGestureService>(UnsupportedScrollGestureService.Instance);
        services.AddSingleton<ILaunchEnvironmentService, UnsupportedLaunchEnvironmentService>();
        services.AddSingleton<ISystemFacts, WindowsSystemFacts>();
        services.AddSingleton<IRuntimeEnvironmentService, WindowsRuntimeEnvironmentService>();
        services.AddSingleton<IHardwareInfo, WindowsHardwareInfo>();
        services.AddSingleton<IShellLauncher, WindowsShellLauncher>();
        services.AddSingleton<IRecycleBinService, WindowsRecycleBinService>();
        services.AddSingleton<IFatalDialogService, WindowsFatalDialogService>();
        services.AddSingleton<IKeyProtectorFactory, WindowsKeyProtectorFactory>();
        services.AddSingleton<IPlatformPathService, WindowsPlatformPathService>();
        services.AddSingleton<ILaunchScriptService, WindowsLaunchScriptService>();
        services.AddSingleton<IServerLaunchScriptService, WindowsServerLaunchScriptService>();
        services.AddSingleton<IShellCommandService, WindowsShellCommandService>();
        services.AddSingleton<IProcessEnvironmentService, WindowsProcessEnvironmentService>();
        services.AddSingleton<IMinecraftPlatformRules, WindowsMinecraftPlatformRules>();

        return services;
    }

    private static PlatformNotSupportedException _Throw(PlatformKind kind)
    {
        return new PlatformNotSupportedException($"Platform {kind.ToString()} is not supported.");
    }
}