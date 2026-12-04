using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PCL.Core.Link.Terracotta;

/// <summary>
/// 陶瓦本机 HTTP 接口客户端。接口仅监听 <c>127.0.0.1</c>，无鉴权，
/// 因此固定关闭代理并限制超时，避免请求被转发到外部。
/// </summary>
public sealed class TerracottaClient : IDisposable
{
    private static readonly HttpClient _Http = new(new HttpClientHandler { UseProxy = false })
    {
        Timeout = TimeSpan.FromSeconds(6)
    };

    private readonly string _Root;

    public TerracottaClient(int port)
    {
        Port = port;
        _Root = $"http://127.0.0.1:{port}";
    }

    public int Port { get; }

    /// <summary>读取 <c>/meta</c> 中的陶瓦版本号。</summary>
    public async Task<string?> GetVersionAsync(CancellationToken token = default)
    {
        var json = await _GetAsync("/meta", token).ConfigureAwait(false);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty("version", out var version)
            ? version.GetString()
            : null;
    }

    /// <summary>读取当前房间状态。</summary>
    public async Task<TerracottaSnapshot> GetStateAsync(CancellationToken token = default)
    {
        var json = await _GetAsync("/state", token).ConfigureAwait(false);
        return TerracottaSnapshot.Parse(json);
    }

    /// <summary>以房主身份开始扫描本机 Minecraft 局域网端口。</summary>
    public Task StartHostAsync(string playerName, string? roomCode, CancellationToken token = default)
    {
        var query = $"?player={Uri.EscapeDataString(playerName)}";
        if (!string.IsNullOrWhiteSpace(roomCode))
            query += $"&room={Uri.EscapeDataString(roomCode.Trim())}";
        return _GetAsync("/state/scanning" + query, token);
    }

    /// <summary>以加入方身份加入指定房间。</summary>
    public Task JoinAsync(string roomCode, string playerName, CancellationToken token = default) =>
        _GetAsync(
            $"/state/guesting?room={Uri.EscapeDataString(roomCode.Trim())}"
            + $"&player={Uri.EscapeDataString(playerName)}",
            token);

    /// <summary>离开当前房间并回到待机状态。</summary>
    public Task LeaveAsync(CancellationToken token = default) => _GetAsync("/state/ide", token);

    /// <summary>请求陶瓦进程优雅退出。</summary>
    public async Task ShutdownAsync(CancellationToken token = default)
    {
        try
        {
            await _GetAsync("/panic?peaceful=true", token).ConfigureAwait(false);
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            // 进程退出时会中断连接，此处忽略
        }
    }

    private async Task<string> _GetAsync(string path, CancellationToken token)
    {
        using var response = await _Http.GetAsync(_Root + path, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
    }

    public void Dispose()
    {
        // 共享 HttpClient 不随实例释放
    }
}
