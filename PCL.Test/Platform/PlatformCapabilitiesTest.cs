using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Platform;

namespace PCL.Test.Platform;

[TestClass]
public sealed class PlatformCapabilitiesTest
{
    [TestMethod]
    public void RendererCapabilitiesMatchPlatform()
    {
        Assert.Contains(GameRenderer.D3D12, PlatformCapabilities.Windows.SupportedRenderers);
        Assert.IsTrue(PlatformCapabilities.Windows.GpuPreferenceEnabledByDefault);
        Assert.AreEqual(
            RendererBackend.MesaLoaderWindows,
            PlatformCapabilities.Windows.RendererBackend);
    }
}
