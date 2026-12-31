using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Platform;

namespace PCL.Test.Platform;

[TestClass]
public sealed class PlatformServiceRegistrationTest
{
    [TestMethod]
    public void OnlyWindowsGameWindowUsesPhysicalPixels()
    {
        Assert.IsTrue(new WindowsMinecraftPlatformRules().GameWindowUsesPhysicalPixels);
    }
}
