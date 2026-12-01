using Microsoft.Extensions.DependencyInjection;
using PCL.Core.Platform;

namespace PCL.Core.UI;

/// <summary>Avalonia UI 服务注册。本分支只支持 Windows。</summary>
public static class AvaloniaUiServiceRegistration
{
    public static IServiceCollection AddAvaloniaUi(
        this IServiceCollection services,
        PlatformKind kind)
    {
        if (kind != PlatformKind.Windows)
            throw new PlatformNotSupportedException($"Platform {kind} is not supported.");

        services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IFileDialogService, FileDialogService>();
        services.AddSingleton<IResourceStore, ResourceStore>();
        services.AddSingleton<ILocalizationBackend>(provider =>
            new LocalizationBackend(provider.GetRequiredService<IUiDispatcher>()));
        services.AddSingleton<IThemeBackend, ThemeBackend>();
        services.AddSingleton<ISystemThemeProvider, SystemThemeProvider>();
        services.AddSingleton<ISystemNotificationService>(provider =>
            new WindowsNotificationService(
                provider.GetRequiredService<IExternalCommandRunner>()));
        return services;
    }
}
