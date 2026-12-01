using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Platform;

namespace PCL.Core.Test.Platform;

[TestClass]
public sealed class LaunchEnvironmentTest
{
    [TestMethod]
    public void UnsupportedLaunchEnvironmentDoesNothing()
    {
        var startInfo = new ProcessStartInfo();
        var service = new UnsupportedLaunchEnvironmentService();
        var logs = new List<string>();
        Assert.IsFalse(service.IsSupported);

        service.ApplyGpuPreference(startInfo, true, logs.Add);
        service.ApplyRenderer(startInfo, 3, logs.Add);

        Assert.IsFalse(startInfo.Environment.ContainsKey("DRI_PRIME"));
        Assert.IsFalse(startInfo.Environment.ContainsKey("LIBGL_ALWAYS_SOFTWARE"));
        Assert.IsEmpty(logs);
    }
}
