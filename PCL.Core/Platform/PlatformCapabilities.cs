using System.Collections.Generic;

namespace PCL.Core.Platform;

/// <summary>平台能力值集合。仅数据，不包含平台行为。</summary>
public sealed record PlatformCapabilities : IPlatformCapabilities
{
    public static PlatformCapabilities Windows { get; } = new()
    {
        SupportsBundledLauncher = true,
        SupportsShortcutIcon = false,
        NativeLibraryExtensions = [".dll"],
        SupportsWindowsStoreDependencies = true,
        SuppressAltMenu = true,
        SupportsDisplayProtocolSelection = false,
        SupportsTitleBarStyleSelection = false,
        SupportsCustomThemes = false,
        SupportsGpuPreference = true,
        GpuPreferenceEnabledByDefault = true,
        RendererBackend = RendererBackend.MesaLoaderWindows,
        SupportedRenderers =
        [
            GameRenderer.Default,
            GameRenderer.Llvmpipe,
            GameRenderer.D3D12,
            GameRenderer.Zink
        ]
    };

    public required bool SupportsBundledLauncher { get; init; }
    public required bool SupportsShortcutIcon { get; init; }
    public required IReadOnlyList<string> NativeLibraryExtensions { get; init; }
    public required bool SupportsWindowsStoreDependencies { get; init; }
    public required bool SuppressAltMenu { get; init; }
    public required bool SupportsDisplayProtocolSelection { get; init; }
    public required bool SupportsTitleBarStyleSelection { get; init; }
    public required bool SupportsCustomThemes { get; init; }
    public required bool SupportsGpuPreference { get; init; }
    public required bool GpuPreferenceEnabledByDefault { get; init; }
    public required RendererBackend RendererBackend { get; init; }
    public required IReadOnlyList<GameRenderer> SupportedRenderers { get; init; }
}
