using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Platform;
using PCL.Platform;

namespace PCL.Core.Test.Platform;

[TestClass]
public sealed class ServerLaunchScriptServiceTest
{
    [TestMethod]
    public void WindowsScriptUsesBatchCommands()
    {
        var service = new WindowsServerLaunchScriptService();
        var script = service.CreateScript(CreateOptions());

        Assert.AreEqual(".bat", service.FileExtension);
        StringAssert.Contains(script, "@echo off");
        StringAssert.Contains(script, "title Test Server");
        StringAssert.Contains(script, "cd /D \"%~dp0\"");
        StringAssert.Contains(script, "\"java\"");
        StringAssert.Contains(script, "pause");
        StringAssert.Contains(script, "\r\n");
        Assert.IsFalse(script.Contains("\n\n", StringComparison.Ordinal));
    }

    private static ServerLaunchScriptOptions CreateOptions()
    {
        return new ServerLaunchScriptOptions(
            "1.21.1-server.jar",
            "Test Server",
            ["EULA instruction"],
            "Server stopped.");
    }
}