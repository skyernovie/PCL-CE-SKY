using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Platform;

namespace PCL.Core.Test.Platform;

[TestClass]
public sealed class PlatformDetectorTest
{
    [TestMethod]
    public void DetectReturnsCurrentOperatingSystem()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.ThrowsExactly<PlatformNotSupportedException>(() => PlatformDetector.Detect());
            return;
        }

        Assert.AreEqual(PlatformKind.Windows, PlatformDetector.Detect());
    }
}
