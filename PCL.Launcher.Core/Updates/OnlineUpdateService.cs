using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using PCL.Core.App;

namespace PCL;

/// <summary>服务器 latest.json 的字段，见《更新服务对接说明》。</summary>
public sealed class OnlineUpdateManifest
{
    public string Version { get; init; } = "";
    public int VersionCode { get; init; }
    public string PublishedAt { get; init; } = "";
    public string DownloadUrl { get; init; } = "";
    public string ChangelogUrl { get; init; } = "";
    public string Changelog { get; init; } = "";
    public string Sha256 { get; init; } = "";
    public long Size { get; init; }
    public string FileName { get; init; } = "";
}

public enum OnlineUpdateState
{
    /// <summary>拿到了清单（是否为新版本看 Manifest.VersionCode）。</summary>
    Success,

    /// <summary>服务端 404：该产品还没有已发布版本。</summary>
    NoRelease,

    /// <summary>网络不可达、超时或非 2xx。</summary>
    NetworkError,

    /// <summary>响应不是合法的 latest.json。</summary>
    InvalidData
}

public sealed record OnlineUpdateCheckResult(
    OnlineUpdateState State,
    OnlineUpdateManifest? Manifest = null,
    string Message = "");

/// <summary>
/// 自建更新服务客户端：检查、下载、校验、替换、重启。
/// 只比较 versionCode；下载到临时目录并校验 size + sha256 后才允许替换。
/// </summary>
public static class OnlineUpdateService
{
    /// <summary>本版本的更新清单地址，界面的地址展示与启动时静默检查都从这里取。</summary>
    public const string CheckUrl = "https://bomod.cn/pclsky/latest.json";

    public const string TempFolderName = "PCL-CE-Update";

    public static string TempFolder => Path.Combine(Path.GetTempPath(), TempFolderName);

    public static string TargetExecutable => Basics.ExecutablePath;

    public static string BackupExecutable => TargetExecutable + ".old";

    public static async Task<OnlineUpdateCheckResult> CheckAsync(
        string url,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            using var response = await http.GetAsync(url, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return new OnlineUpdateCheckResult(OnlineUpdateState.NoRelease);

            if (!response.IsSuccessStatusCode)
                return new OnlineUpdateCheckResult(
                    OnlineUpdateState.NetworkError,
                    Message: $"HTTP {(int)response.StatusCode}");

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new OnlineUpdateCheckResult(OnlineUpdateState.InvalidData, Message: "根节点不是对象");

            var manifest = new OnlineUpdateManifest
            {
                Version = ReadString(root, "version"),
                VersionCode = ReadInt(root, "versionCode"),
                PublishedAt = ReadString(root, "publishedAt"),
                DownloadUrl = ReadString(root, "downloadUrl"),
                ChangelogUrl = ReadString(root, "changelogUrl"),
                Changelog = ReadString(root, "changelog"),
                Sha256 = ReadString(root, "sha256"),
                Size = ReadLong(root, "size"),
                FileName = ReadString(root, "fileName")
            };

            if (manifest.VersionCode <= 0)
                return new OnlineUpdateCheckResult(OnlineUpdateState.InvalidData, Message: "缺少 versionCode");
            if (string.IsNullOrWhiteSpace(manifest.DownloadUrl))
                return new OnlineUpdateCheckResult(OnlineUpdateState.InvalidData, Message: "缺少 downloadUrl");

            return new OnlineUpdateCheckResult(OnlineUpdateState.Success, manifest);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LauncherCommon.Log($"[Update] 读取更新清单失败：{ex.Message}", LauncherLogLevel.Debug);
            return new OnlineUpdateCheckResult(OnlineUpdateState.NetworkError, Message: ex.Message);
        }
    }

    /// <summary>下载更新包到临时目录，校验通过后返回本地路径。</summary>
    public static async Task<string> DownloadAsync(
        OnlineUpdateManifest manifest,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(TempFolder);
        var target = Path.Combine(TempFolder, "PCL.Launcher.exe");
        var partial = target + ".part";

        try
        {
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            using var response = await http
                .GetAsync(manifest.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var total = manifest.Size > 0
                ? manifest.Size
                : response.Content.Headers.ContentLength ?? 0;

            await using (var file = File.Create(partial))
            {
                await using var stream = await response.Content
                    .ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                var buffer = new byte[81920];
                long received = 0;
                int read;
                while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    received += read;
                    if (total > 0)
                        progress?.Report(Math.Min(1d, (double)received / total));
                }
            }

            if (File.Exists(target))
                File.Delete(target);
            File.Move(partial, target);

            await VerifyAsync(target, manifest, cancellationToken).ConfigureAwait(false);
            progress?.Report(1d);
            return target;
        }
        catch
        {
            TryDelete(partial);
            TryDelete(target);
            throw;
        }
    }

    private static async Task VerifyAsync(
        string path,
        OnlineUpdateManifest manifest,
        CancellationToken cancellationToken)
    {
        var length = new FileInfo(path).Length;
        if (manifest.Size > 0 && length != manifest.Size)
            throw new InvalidDataException($"文件大小不符：{length} != {manifest.Size}");

        if (string.IsNullOrWhiteSpace(manifest.Sha256))
        {
            LauncherCommon.Log("[Update] 清单未提供 sha256，跳过哈希校验", LauncherLogLevel.Debug);
            return;
        }

        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        var actual = Convert.ToHexString(hash).ToLowerInvariant();
        if (!actual.Equals(manifest.Sha256.Trim().ToLowerInvariant(), StringComparison.Ordinal))
            throw new InvalidDataException($"SHA-256 不符：{actual}");
    }

    /// <summary>
    /// 用已校验的临时文件替换当前 exe：先把运行中的 exe 改名为 .old，再写入新文件，
    /// 任一步失败则回滚。Windows 允许重命名正在运行的 exe，但不允许直接删除/覆盖。
    /// </summary>
    public static void Apply(string downloadedPath)
    {
        var exe = TargetExecutable;
        var backup = BackupExecutable;

        if (!File.Exists(downloadedPath))
            throw new FileNotFoundException("找不到下载好的更新包", downloadedPath);

        TryDelete(backup);
        File.Move(exe, backup);
        try
        {
            File.Copy(downloadedPath, exe, true);
        }
        catch (Exception ex)
        {
            try
            {
                if (!File.Exists(exe) && File.Exists(backup))
                    File.Move(backup, exe);
            }
            catch
            {
                // 回滚失败时保持 .old 存在，用户仍可手动改名恢复
            }

            throw new IOException(ex.Message, ex);
        }

        TryDelete(downloadedPath);
    }

    /// <summary>重启启动器，由调用方随后退出当前进程。</summary>
    public static void Restart()
    {
        Process.Start(new ProcessStartInfo(TargetExecutable)
        {
            UseShellExecute = true,
            WorkingDirectory = Basics.ExecutableDirectory
        });
    }

    /// <summary>清理上次更新留下的 .old 文件，启动时调用。</summary>
    public static void CleanupLeftovers()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(Basics.ExecutableDirectory, "*.old"))
                TryDelete(file);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log($"[Update] 清理旧版本文件失败：{ex.Message}", LauncherLogLevel.Debug);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // 被占用时留给下次启动清理
        }
    }

    private static string ReadString(JsonElement root, string name)
        => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static int ReadInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
            return 0;
        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt32(out var number) => number,
            JsonValueKind.String when int.TryParse(value.GetString(), out var parsed) => parsed,
            _ => 0
        };
    }

    private static long ReadLong(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
            return 0;
        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt64(out var number) => number,
            JsonValueKind.String when long.TryParse(value.GetString(), out var parsed) => parsed,
            _ => 0
        };
    }
}
