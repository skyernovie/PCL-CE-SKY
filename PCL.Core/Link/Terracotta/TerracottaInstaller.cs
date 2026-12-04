using System;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;
using PCL.Core.IO;
using PCL.Core.Logging;

namespace PCL.Core.Link.Terracotta;

/// <summary>
/// 陶瓦官方核心的下载与安装。核心以未修改的官方二进制形式独立分发，
/// 安装目录与 EasyTier 完全隔离，避免互相覆盖。
/// </summary>
public static class TerracottaInstaller
{
    /// <summary>固定的陶瓦版本，与官方发行包保持一致。</summary>
    public const string Version = "0.4.2";

    private const string LogModule = "Terracotta";
    private static readonly SemaphoreSlim _Gate = new(1, 1);
    private static readonly TimeSpan _DownloadTimeout = TimeSpan.FromMinutes(10);

    /// <summary>当前平台对应的官方发行包文件名。</summary>
    public static string? ArchiveName => RuntimeInformation.ProcessArchitecture switch
    {
        Architecture.X64 => $"terracotta-{Version}-windows-x86_64-pkg.tar.gz",
        Architecture.Arm64 => $"terracotta-{Version}-windows-arm64-pkg.tar.gz",
        _ => null
    };

    /// <summary>已知发行包摘要；未知时返回 <see langword="null" /> 表示跳过校验。</summary>
    private static string? _ExpectedHash => RuntimeInformation.ProcessArchitecture == Architecture.X64
        ? "07ebe139e3ca5f74576e58b1a96efe59abdfbe148d3f1a49bfdca8b6f70745f0"
        : null;

    public static string InstallRoot => Path.Combine(Paths.SharedLocalData, "Terracotta", Version);

    /// <summary>已安装的核心可执行文件路径；未安装时返回 <see langword="null" />。</summary>
    public static string? ExecutablePath
    {
        get
        {
            var path = Path.Combine(InstallRoot, "app", "terracotta.exe");
            return File.Exists(path) ? path : null;
        }
    }

    public static bool IsInstalled => ExecutablePath is not null;

    /// <summary>按优先级返回官方发行包下载地址。</summary>
    public static string[] GetDownloadUrls(string archiveName) =>
    [
        $"https://github.com/burningtnt/Terracotta/releases/download/v{Version}/{archiveName}",
        $"https://gitee.com/burningtnt/Terracotta/releases/download/v{Version}/{archiveName}"
    ];

    /// <summary>确保官方核心已安装，返回可执行文件路径。</summary>
    /// <exception cref="PlatformNotSupportedException">当前平台没有官方发行包。</exception>
    /// <exception cref="IOException">下载或解压失败。</exception>
    public static async Task<string> EnsureInstalledAsync(
        IProgress<double>? progress = null,
        CancellationToken token = default)
    {
        if (ExecutablePath is { } installed) return installed;

        var archiveName = ArchiveName
            ?? throw new PlatformNotSupportedException("Terracotta does not provide a build for this platform.");

        await _Gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (ExecutablePath is { } installedAgain) return installedAgain;

            Directory.CreateDirectory(InstallRoot);
            var archivePath = Path.Combine(InstallRoot, $".download-{Guid.NewGuid():N}.tar.gz");
            try
            {
                await _DownloadAsync(archiveName, archivePath, progress, token).ConfigureAwait(false);
                await _InstallAsync(archivePath, token).ConfigureAwait(false);
                _CleanupOldVersions();
            }
            finally
            {
                _TryDeleteFile(archivePath);
            }

            return ExecutablePath
                ?? throw new IOException("陶瓦核心解压后缺少 terracotta.exe。");
        }
        finally
        {
            _Gate.Release();
        }
    }

    private static async Task _DownloadAsync(
        string archiveName,
        string archivePath,
        IProgress<double>? progress,
        CancellationToken token)
    {
        Exception? lastError = null;
        foreach (var url in GetDownloadUrls(archiveName))
            try
            {
                LogWrapper.Info(LogModule, $"下载陶瓦核心：{url}");

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(_DownloadTimeout);

                using var response = await TerracottaHttp.Shared
                    .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                    .ConfigureAwait(false);
                response.EnsureSuccessStatusCode();

                var total = response.Content.Headers.ContentLength ?? 0;
                await using var source = await response.Content
                    .ReadAsStreamAsync(timeout.Token)
                    .ConfigureAwait(false);
                await using var target = new FileStream(
                    archivePath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    true);

                var buffer = new byte[81920];
                long copied = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read), timeout.Token).ConfigureAwait(false);
                    copied += read;
                    if (total > 0) progress?.Report((double)copied / total);
                }

                var expected = _ExpectedHash;
                if (expected is not null)
                {
                    target.Position = 0;
                    var actual = Convert.ToHexString(
                            await SHA256.HashDataAsync(target, timeout.Token).ConfigureAwait(false))
                        .ToLowerInvariant();
                    if (!string.Equals(actual, expected, StringComparison.Ordinal))
                        throw new InvalidDataException("陶瓦核心下载包摘要校验失败。");
                }

                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException
                                       || !token.IsCancellationRequested)
            {
                lastError = ex;
                LogWrapper.Warn(ex, LogModule, $"从 {url} 下载陶瓦核心失败");
                _TryDeleteFile(archivePath);
            }

        throw new IOException("下载陶瓦核心失败，请检查网络连接。", lastError);
    }

    private static async Task _InstallAsync(string archivePath, CancellationToken token)
    {
        var stagingRoot = Path.Combine(InstallRoot, $".staging-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingRoot);
        try
        {
            var extractRoot = Path.Combine(stagingRoot, "extract");
            await Files.ExtractFileAsync(archivePath, extractRoot, cancellationToken: token)
                .ConfigureAwait(false);

            string? executable = null;
            foreach (var candidate in Directory.EnumerateFiles(
                         extractRoot,
                         "terracotta*.exe",
                         SearchOption.AllDirectories))
                if (string.Equals(
                        Path.GetFileName(candidate),
                        "terracotta.exe",
                        StringComparison.OrdinalIgnoreCase))
                {
                    executable = candidate;
                    break;
                }

            if (executable is null)
                throw new InvalidDataException("陶瓦核心压缩包结构不符合预期。");

            var finalRoot = Path.Combine(InstallRoot, "app");
            if (Directory.Exists(finalRoot)) Directory.Delete(finalRoot, true);
            Directory.Move(Path.GetDirectoryName(executable)!, finalRoot);
        }
        finally
        {
            _TryDeleteDirectory(stagingRoot);
        }
    }

    private static void _CleanupOldVersions()
    {
        var root = Path.Combine(Paths.SharedLocalData, "Terracotta");
        if (!Directory.Exists(root)) return;

        foreach (var folder in Directory.GetDirectories(root))
        {
            if (string.Equals(Path.GetFileName(folder), Version, StringComparison.Ordinal)) continue;
            try
            {
                Directory.Delete(folder, true);
            }
            catch (Exception ex)
            {
                LogWrapper.Warn(ex, LogModule, $"清理旧版本陶瓦失败：{folder}");
            }
        }
    }

    private static void _TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, LogModule, $"清理陶瓦临时文件失败：{path}");
        }
    }

    private static void _TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, LogModule, $"清理陶瓦临时目录失败：{path}");
        }
    }
}

/// <summary>陶瓦相关下载共用的 HTTP 客户端（不使用系统代理，避免污染官方源）。</summary>
internal static class TerracottaHttp
{
    public static readonly HttpClient Shared = new(new HttpClientHandler { UseProxy = false })
    {
        Timeout = Timeout.InfiniteTimeSpan
    };
}
