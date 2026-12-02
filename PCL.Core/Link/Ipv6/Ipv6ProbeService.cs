using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.IO.Net;

namespace PCL.Core.Link.Ipv6;

/// <summary>单个公网 IPv6 地址的实测结果。</summary>
/// <param name="OutboundOk">是否成功通过该地址访问外部检测站。</param>
/// <param name="EchoMatches">检测站回显的出口 IP 是否与本地地址一致（不一致说明处于 NAT66 之后）。</param>
public sealed record Ipv6AddressProbe(
    string InterfaceName,
    IPAddress Address,
    bool OutboundOk,
    bool EchoMatches,
    string? EchoIp,
    long LatencyMs,
    string? FailureReason);

/// <summary>
/// IPv6 公网连通性实测：不能只看网卡地址就认定公网，
/// 必须把连接绑定到候选本地地址后真实访问外部检测站，用回显 IP 验证。
/// </summary>
public static partial class Ipv6ProbeService
{
    private static readonly string[] EchoSites =
    [
        "https://api6.ipify.org",
        "https://v6.ident.me",
        "https://test-ipv6.com/ipv6/?callback=ip"
    ];

    private static readonly TimeSpan SiteTimeout = TimeSpan.FromSeconds(5);

    [GeneratedRegex(@"[0-9A-Fa-f:]{4,}")]
    private static partial Regex Ipv6CandidateRegex();

    /// <summary>并行实测所有物理网卡上的公网 IPv6 地址。</summary>
    public static async Task<List<Ipv6AddressProbe>> ProbeAllAsync(CancellationToken ct)
    {
        var candidates = NetworkInterfaceUtils.GetPublicIPv6Addresses();
        var probes = await Task.WhenAll(
            candidates.Select(c => ProbeAsync(c.InterfaceName, c.Address, ct)));
        return [.. probes];
    }

    /// <summary>实测单个地址：依次尝试多个外部检测站，互为兜底。</summary>
    public static async Task<Ipv6AddressProbe> ProbeAsync(
        string interfaceName,
        IPAddress address,
        CancellationToken ct)
    {
        string? lastError = null;
        foreach (var site in EchoSites)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var handler = new SocketsHttpHandler
                {
                    UseProxy = false,
                    ConnectCallback = async (context, token) =>
                    {
                        var socket = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp)
                        {
                            NoDelay = true
                        };
                        try
                        {
                            socket.Bind(new IPEndPoint(address, 0));
                            await socket.ConnectAsync(context.DnsEndPoint, token);
                            return new NetworkStream(socket, ownsSocket: true);
                        }
                        catch
                        {
                            socket.Dispose();
                            throw;
                        }
                    }
                };
                using var client = new HttpClient(handler) { Timeout = SiteTimeout };
                var watch = Stopwatch.StartNew();
                var body = await client.GetStringAsync(site, ct);
                watch.Stop();

                var echo = _ExtractIpv6(body);
                if (echo is null)
                {
                    lastError = $"检测站 {site} 返回内容无法解析";
                    continue;
                }

                return new Ipv6AddressProbe(
                    interfaceName,
                    address,
                    true,
                    echo.Equals(address),
                    echo.ToString(),
                    watch.ElapsedMilliseconds,
                    null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastError = ex is TaskCanceledException
                    ? $"检测站 {site} 超时"
                    : $"{site}: {ex.Message}";
            }
        }

        return new Ipv6AddressProbe(
            interfaceName, address, false, false, null, 0, lastError ?? "所有检测站均不可达");
    }

    private static IPAddress? _ExtractIpv6(string body)
    {
        foreach (Match match in Ipv6CandidateRegex().Matches(body))
        {
            if (IPAddress.TryParse(match.Value, out var ip)
                && ip.AddressFamily == AddressFamily.InterNetworkV6)
                return ip;
        }
        return null;
    }
}