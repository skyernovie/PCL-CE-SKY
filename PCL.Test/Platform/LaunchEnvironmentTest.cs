using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Platform;
using PCL.Platform;

namespace PCL.Test.Platform;

[TestClass]
public sealed class LaunchEnvironmentTest
{
    private static readonly string[] GraphicsEnvironmentKeys =
    [
        "DRI_PRIME",
        "__NV_PRIME_RENDER_OFFLOAD",
        "__GLX_VENDOR_LIBRARY_NAME",
        "__VK_LAYER_NV_optimus",
        "LIBGL_ALWAYS_SOFTWARE",
        "GALLIUM_DRIVER",
        "MESA_LOADER_DRIVER_OVERRIDE"
    ];

    [TestMethod]
    public void UnsupportedLaunchEnvironmentDoesNothing()
    {
        var startInfo = CreateStartInfo();
        var service = new UnsupportedLaunchEnvironmentService();
        var logs = new List<string>();
        Assert.IsFalse(service.IsSupported);

        service.ApplyGpuPreference(startInfo, true, logs.Add);
        service.ApplyRenderer(startInfo, GameRenderer.Zink, logs.Add);

        Assert.IsFalse(startInfo.Environment.ContainsKey("DRI_PRIME"));
        Assert.IsFalse(startInfo.Environment.ContainsKey("LIBGL_ALWAYS_SOFTWARE"));
        Assert.IsEmpty(logs);
    }

    private static ProcessStartInfo CreateStartInfo()
    {
        var startInfo = new ProcessStartInfo();
        foreach (var key in GraphicsEnvironmentKeys)
            startInfo.Environment.Remove(key);
        return startInfo;
    }
}
