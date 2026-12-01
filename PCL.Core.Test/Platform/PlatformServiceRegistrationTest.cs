using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Platform;
using PCL.Platform;

namespace PCL.Core.Test.Platform;

[TestClass]
public sealed class PlatformServiceRegistrationTest
{
    [TestMethod]
    public void DetectedPlatformServicesResolveFromContainer()
    {
        var kind = PlatformDetector.Detect();
        using var provider = new ServiceCollection()
            .AddPlatformServices(kind)
            .BuildServiceProvider();

        Assert.IsNotNull(provider.GetRequiredService<IPlatformPathService>());
        Assert.IsNotNull(provider.GetRequiredService<ILaunchScriptService>());
        Assert.IsNotNull(provider.GetRequiredService<IServerLaunchScriptService>());
        Assert.IsNotNull(provider.GetRequiredService<IShellCommandService>());
        Assert.IsNotNull(provider.GetRequiredService<IProcessEnvironmentService>());
        Assert.IsNotNull(provider.GetRequiredService<IMinecraftPlatformRules>());
        Assert.IsNotNull(provider.GetRequiredService<IJavaPlatformInfo>());
        Assert.IsNotNull(provider.GetRequiredService<IRecycleBinService>());
        Assert.IsNotNull(provider.GetRequiredService<IRuntimeEnvironmentService>());
        Assert.IsNotNull(provider.GetRequiredService<IExternalCommandRunner>());
        Assert.IsNotNull(provider.GetRequiredService<IElevationService>());
        Assert.IsNotNull(provider.GetRequiredService<IProcessLauncher>());
        Assert.IsNotNull(provider.GetRequiredService<IScrollGestureService>());
    }

    [TestMethod]
    public void OnlyWindowsGameWindowUsesPhysicalPixels()
    {
        Assert.IsTrue(new WindowsMinecraftPlatformRules().GameWindowUsesPhysicalPixels);
    }
}