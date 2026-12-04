using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;
using PCL.Core.App.IoC;
using PCL.Core.Logging;

namespace PCL.Core.Link.Terracotta;

/// <summary>
/// 官方陶瓦核心的进程与接口会话：负责安装、以 <c>--hmcl</c> 方式启动、发现端口与退出清理。
/// 仅在本启动器自己拉起核心时才允许结束该进程，共享实例只做连接与状态读取。
/// </summary>
[LifecycleScope("terracotta", "陶瓦联机", false)]
public partial class TerracottaService
{
    private const string LogModule = "Terracotta";
    private static readonly object _Lock = new();
    private static Process? _Process;
    private static TerracottaClient? _Client;
    private static bool _Owned;
    private static string? _PortFile;

    /// <summary>当前是否已连接到陶瓦核心。</summary>
    public static bool IsConnected
    {
        get
        {
            lock (_Lock) return _Client is not null;
        }
    }

    /// <summary>核心报告的版本号。</summary>
    public static string? CoreVersion { get; private set; }

    /// <summary>连接到陶瓦核心，必要时先安装并启动官方核心。</summary>
    /// <param name="installProgress">安装进度，取值 0-1。</param>
    /// <param name="token">取消标记。</param>
    public static async Task<TerracottaClient> ConnectAsync(
        IProgress<double>? installProgress,
        CancellationToken token = default)
    {
        lock (_Lock)
            if (_Client is not null)
                return _Client;

        if (await _TryAdoptExistingAsync(token).ConfigureAwait(false) is { } adopted)
            return adopted;

        var executable = await TerracottaInstaller
            .EnsureInstalledAsync(installProgress, token)
            .ConfigureAwait(false);

        var portFile = Path.Combine(Paths.Temp, "terracotta", $"port-{Guid.NewGuid():N}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(portFile)!);
        TryDeleteFile(portFile);

        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(executable)!
        };
        startInfo.ArgumentList.Add("--hmcl");
        startInfo.ArgumentList.Add(portFile);

        Process? process = null;
        try
        {
            process = Process.Start(startInfo);
            var port = await _WaitPortAsync(portFile, process, token).ConfigureAwait(false);
            if (port is null)
                throw new IOException("陶瓦核心未能启动，请稍后重试。");

            var client = new TerracottaClient(port.Value);
            CoreVersion = await client.GetVersionAsync(token).ConfigureAwait(false);

            lock (_Lock)
            {
                _Process = process;
                _Client = client;
                _Owned = true;
                _PortFile = portFile;
            }

            LogWrapper.Info(LogModule, $"已启动陶瓦核心 {CoreVersion}（端口 {port}）");
            return client;
        }
        catch
        {
            if (process is { HasExited: false })
                try
                {
                    process.Kill(true);
                }
                catch (Exception ex)
                {
                    LogWrapper.Warn(ex, LogModule, "结束陶瓦核心失败");
                }

            process?.Dispose();
            TryDeleteFile(portFile);

            // 启动失败时可能存在由其他程序启动的陶瓦实例
            if (await _TryAdoptExistingAsync(token).ConfigureAwait(false) is { } fallback)
                return fallback;
            throw;
        }
    }

    /// <summary>读取当前房间状态；未连接时返回 <see langword="null" />。</summary>
    public static async Task<TerracottaSnapshot?> GetStateAsync(CancellationToken token = default)
    {
        TerracottaClient? client;
        lock (_Lock) client = _Client;
        if (client is null) return null;
        return await client.GetStateAsync(token).ConfigureAwait(false);
    }

    /// <summary>结束当前会话；仅在核心由本启动器启动时请求其退出。</summary>
    public static async Task ShutdownAsync()
    {
        TerracottaClient? client;
        Process? process;
        bool owned;
        string? portFile;
        lock (_Lock)
        {
            client = _Client;
            process = _Process;
            owned = _Owned;
            portFile = _PortFile;
            _Client = null;
            _Process = null;
            _Owned = false;
            _PortFile = null;
            CoreVersion = null;
        }

        if (owned && client is not null)
        {
            try
            {
                await client.ShutdownAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogWrapper.Warn(ex, LogModule, "请求陶瓦核心退出失败");
            }

            try
            {
                if (process is { HasExited: false })
                {
                    await process.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token)
                        .ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
                if (process is { HasExited: false })
                    try
                    {
                        process.Kill(true);
                    }
                    catch (Exception ex)
                    {
                        LogWrapper.Warn(ex, LogModule, "结束陶瓦核心失败");
                    }
            }
        }

        client?.Dispose();
        process?.Dispose();
        if (portFile is not null) TryDeleteFile(portFile);
    }

    [LifecycleStop]
    private static async Task _StopAsync()
    {
        if (IsConnected) await ShutdownAsync().ConfigureAwait(false);
    }

    private static async Task<TerracottaClient?> _TryAdoptExistingAsync(CancellationToken token)
    {
        var port = _ReadLockFilePort();
        if (port is null) return null;

        var client = new TerracottaClient(port.Value);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            CoreVersion = await client.GetVersionAsync(timeout.Token).ConfigureAwait(false);

            lock (_Lock)
            {
                _Client = client;
                _Owned = false;
            }

            LogWrapper.Info(LogModule, $"已连接现有的陶瓦核心（端口 {port}）");
            return client;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogWrapper.Debug(LogModule, $"检测到的陶瓦端口 {port} 不可用：{ex.Message}");
            client.Dispose();
            return null;
        }
    }

    /// <summary>读取陶瓦锁文件中的端口（2 字节大端）。</summary>
    private static int? _ReadLockFilePort()
    {
        try
        {
            var path = Path.Combine(Path.GetTempPath(), "terracotta", "terracotta.lock");
            if (!File.Exists(path)) return null;
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length < 2) return null;
            var port = (bytes[0] << 8) | bytes[1];
            return port is > 0 and <= 65535 ? port : null;
        }
        catch (Exception ex)
        {
            LogWrapper.Debug(LogModule, $"读取陶瓦锁文件失败：{ex.Message}");
            return null;
        }
    }

    private static async Task<int?> _WaitPortAsync(
        string portFile,
        Process? process,
        CancellationToken token)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(25);
        while (DateTime.UtcNow < deadline)
        {
            token.ThrowIfCancellationRequested();
            if (TryReadPort(portFile) is { } port) return port;

            if (process is { HasExited: true } && process.ExitCode != 0)
            {
                // 引导进程异常退出；交给锁文件回退逻辑处理
                LogWrapper.Warn(LogModule, $"陶瓦引导进程退出，代码 {process.ExitCode}");
                return null;
            }

            await Task.Delay(200, token).ConfigureAwait(false);
        }

        return null;
    }

    /// <summary>读取 <c>--hmcl</c> 写出的端口文件。</summary>
    internal static int? TryReadPort(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var text = File.ReadAllText(path);
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.TryGetProperty("port", out var node)
                && node.TryGetInt32(out var port)
                && port is > 0 and <= 65535)
                return port;
        }
        catch (Exception)
        {
            // 文件可能尚未写完，继续等待
        }

        return null;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex)
        {
            LogWrapper.Debug(LogModule, $"清理临时文件失败：{ex.Message}");
        }
    }
}
