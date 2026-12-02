using System.Collections.ObjectModel;
using System.Net;
using System.Text.Json;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Link;
using PCL.Core.Link.Ipv6;
using PCL.Core.Link.McPing;
using PCL.Core.Logging;
using PCL.Core.ViewModel;
using PCL.Platform;

namespace PCL;

/// <summary>IPv6 公网联机页的总体结论。</summary>
public enum Ipv6Conclusion
{
    Detecting,
    Usable,
    FirewallPending,
    OutboundFail,
    NoAddress
}

/// <summary>地址列表中的一行。</summary>
public sealed class Ipv6AddressItem(
    string address,
    string interfaceName,
    bool outboundOk,
    bool echoMatches,
    long latencyMs,
    string? failReason)
{
    public string Address { get; } = address;
    public string InterfaceName { get; } = interfaceName;
    public bool OutboundOk { get; } = outboundOk;
    public bool EchoMatches { get; } = echoMatches;
    public long LatencyMs { get; } = latencyMs;
    public string? FailReason { get; } = failReason;
}

/// <summary>扫描到的局域网世界。</summary>
public sealed record FoundWorldItem(string Name, int Port);

/// <summary>IPv6 公网联机页视图模型：实测驱动，一次通过即免设置。</summary>
public partial class PageLinkIpv6ViewModel : ViewModelBase
{
    private CancellationTokenSource? _probeCts;
    private CancellationTokenSource? _scanCts;
    private bool _probing;
    private bool _scanning;

    [ObservableProperty]
    public partial Ipv6Conclusion Conclusion { get; set; } = Ipv6Conclusion.Detecting;

    [ObservableProperty] public partial bool IsDetecting { get; set; }

    [ObservableProperty] public partial bool IsScanning { get; set; }

    [ObservableProperty]
    public partial Ipv6AddressItem? SelectedAddress { get; set; }

    [ObservableProperty] public partial string Port { get; set; } = "25565";

    [ObservableProperty] public partial bool FirewallAllowed { get; set; }

    [ObservableProperty] public partial bool FirewallFixing { get; set; }

    [ObservableProperty] public partial bool DefaultOutboundBlocked { get; set; }

    public ObservableCollection<Ipv6AddressItem> Addresses { get; } = [];

    public ObservableCollection<FoundWorldItem> Worlds { get; } = [];

    public string StatusText => Lang.Text($"Link.Ipv6.Status.{Conclusion}");

    public string StatusHint => Conclusion switch
    {
        Ipv6Conclusion.Usable => Lang.Text("Link.Ipv6.Status.Hint.Usable"),
        Ipv6Conclusion.FirewallPending => Lang.Text("Link.Ipv6.Status.Hint.FirewallPending"),
        Ipv6Conclusion.OutboundFail => Lang.Text("Link.Ipv6.Status.Hint.OutboundFail"),
        Ipv6Conclusion.NoAddress => Lang.Text("Link.Ipv6.Status.Hint.NoAddress"),
        _ => Lang.Text("Link.Ipv6.Status.Hint.Detecting")
    };

    /// <summary>MyHint 主题索引：蓝=可用/检测中，黄=待放行，红=失败。</summary>
    public int StatusHintThemeIndex => Conclusion switch
    {
        Ipv6Conclusion.FirewallPending => 2,
        Ipv6Conclusion.OutboundFail or Ipv6Conclusion.NoAddress => 1,
        _ => 0
    };

    public bool PortValid =>
        int.TryParse(Port, out var port) && port is >= 1 and <= 65535;

    public bool PortInvalidVisible => !PortValid && Port.Length > 0;

    public string ConnectionAddress =>
        SelectedAddress is { OutboundOk: true } selected && PortValid
            ? $"[{selected.Address}]:{Port}"
            : string.Empty;

    public bool CanCopyConnection => ConnectionAddress.Length > 0;

    public bool AddressListVisible => Addresses.Count > 0;

    public bool AddressListEmptyVisible => !IsDetecting && Addresses.Count == 0;

    public bool RouterHintVisible => Conclusion == Ipv6Conclusion.OutboundFail;

    public bool FirewallCardVisible =>
        !FirewallAllowed && Conclusion == Ipv6Conclusion.FirewallPending;

    public bool WorldsEmptyVisible => !IsScanning && Worlds.Count == 0;

    public bool ErrorVisible => !string.IsNullOrEmpty(Error);

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(Error))
            OnPropertyChanged(nameof(ErrorVisible));
    }

    public string ScanButtonText => Lang.Text(
        IsScanning ? "Link.Ipv6.Worlds.Scanning" : "Link.Ipv6.Worlds.Scan");

    public string FixFirewallButtonText => Lang.Text(
        FirewallFixing ? "Link.Ipv6.Firewall.Fixing" : "Link.Ipv6.Firewall.Fix");

    partial void OnConclusionChanged(Ipv6Conclusion value)
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusHint));
        OnPropertyChanged(nameof(StatusHintThemeIndex));
        OnPropertyChanged(nameof(RouterHintVisible));
        OnPropertyChanged(nameof(FirewallCardVisible));
    }

    partial void OnIsDetectingChanged(bool value)
    {
        OnPropertyChanged(nameof(AddressListEmptyVisible));
    }

    partial void OnIsScanningChanged(bool value)
    {
        OnPropertyChanged(nameof(ScanButtonText));
        OnPropertyChanged(nameof(WorldsEmptyVisible));
    }

    partial void OnFirewallFixingChanged(bool value)
    {
        OnPropertyChanged(nameof(FixFirewallButtonText));
    }

    partial void OnFirewallAllowedChanged(bool value)
    {
        OnPropertyChanged(nameof(FirewallCardVisible));
    }

    partial void OnSelectedAddressChanged(Ipv6AddressItem? value)
    {
        OnPropertyChanged(nameof(ConnectionAddress));
        OnPropertyChanged(nameof(CanCopyConnection));
    }

    partial void OnPortChanged(string value)
    {
        OnPropertyChanged(nameof(PortValid));
        OnPropertyChanged(nameof(PortInvalidVisible));
        OnPropertyChanged(nameof(ConnectionAddress));
        OnPropertyChanged(nameof(CanCopyConnection));
    }

    /// <summary>进页/刷新入口：先显示缓存结论，再后台实测更新。</summary>
    public void Reload()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(Reload);
            return;
        }

        _LoadCache();
        _ = RunProbeAsync();
    }

    /// <summary>页面离开时取消进行中的检测与扫描。</summary>
    public void CancelPending()
    {
        _probeCts?.Cancel();
        _scanCts?.Cancel();
    }

    [RelayCommand]
    public async Task RunProbeAsync()
    {
        if (_probing) return;
        _probing = true;
        IsDetecting = true;
        if (Conclusion != Ipv6Conclusion.Usable)
            Conclusion = Ipv6Conclusion.Detecting;

        _probeCts?.Cancel();
        _probeCts = new CancellationTokenSource();
        var ct = _probeCts.Token;

        try
        {
            var probes = await Task.Run(() => Ipv6ProbeService.ProbeAllAsync(ct), ct);
            var firewall = await Task.Run(() => WindowsIpv6FirewallService.CheckAsync(ct), ct);
            ct.ThrowIfCancellationRequested();

            Addresses.Clear();
            foreach (var probe in probes)
                Addresses.Add(new Ipv6AddressItem(
                    probe.Address.ToString(),
                    probe.InterfaceName,
                    probe.OutboundOk,
                    probe.EchoMatches,
                    probe.LatencyMs,
                    probe.FailureReason));
            OnPropertyChanged(nameof(AddressListVisible));
            OnPropertyChanged(nameof(AddressListEmptyVisible));

            var best = probes.FirstOrDefault(p => p is { OutboundOk: true, EchoMatches: true })
                ?? probes.FirstOrDefault(p => p.OutboundOk);
            SelectedAddress = best is null
                ? null
                : Addresses.FirstOrDefault(a => a.Address == best.Address.ToString());

            FirewallAllowed = firewall.JavaInboundAllowed;
            DefaultOutboundBlocked = firewall.DefaultOutboundBlocked;

            Conclusion = probes.Count == 0
                ? Ipv6Conclusion.NoAddress
                : best is null
                    ? Ipv6Conclusion.OutboundFail
                    : firewall.JavaInboundAllowed
                        ? Ipv6Conclusion.Usable
                        : Ipv6Conclusion.FirewallPending;

            _SaveCache(best, firewall.JavaInboundAllowed);
        }
        catch (OperationCanceledException)
        {
            // 页面离开或主动取消，保留当前状态
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Ipv6Probe", "IPv6 实测失败");
            Conclusion = Ipv6Conclusion.OutboundFail;
        }
        finally
        {
            _probing = false;
            IsDetecting = false;
        }
    }

    [RelayCommand]
    public async Task FixFirewallAsync()
    {
        if (FirewallFixing) return;
        FirewallFixing = true;
        try
        {
            var outcome = await Task.Run(() => WindowsIpv6FirewallService.FixAsync());
            switch (outcome)
            {
                case FirewallFixOutcome.Fixed:
                    var recheck = await Task.Run(() => WindowsIpv6FirewallService.CheckAsync());
                    FirewallAllowed = recheck.JavaInboundAllowed;
                    if (recheck.JavaInboundAllowed
                        && Conclusion == Ipv6Conclusion.FirewallPending)
                        Conclusion = Ipv6Conclusion.Usable;
                    break;
                case FirewallFixOutcome.CancelledByUser:
                    Error = Lang.Text("Link.Ipv6.Firewall.AdminRequired");
                    break;
                default:
                    Error = Lang.Text("Link.Ipv6.Firewall.Failed");
                    break;
            }
        }
        finally
        {
            FirewallFixing = false;
        }
    }

    [RelayCommand]
    public async Task ScanWorldsAsync()
    {
        if (_scanning) return;
        _scanning = true;
        IsScanning = true;
        Worlds.Clear();
        OnPropertyChanged(nameof(WorldsEmptyVisible));

        _scanCts?.Cancel();
        _scanCts = new CancellationTokenSource();
        var ct = _scanCts.Token;

        try
        {
            await Task.Run(async () =>
            {
                var recordedPorts = new HashSet<int>();
                using var listener = new BroadcastListener();
                var handler = new Action<BroadcastRecord, IPEndPoint>((info, _) =>
                    Task.Run(async () =>
                    {
                        lock (recordedPorts)
                        {
                            if (!recordedPorts.Add(info.Address.Port)) return;
                        }

                        using var pinger = McPingServiceFactory.CreateService(
                            new IPEndPoint(IPAddress.Loopback, info.Address.Port));
                        using var pingCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        pingCts.CancelAfter(2000);
                        try
                        {
                            var ping = await pinger.PingAsync(pingCts.Token);
                            if (ping is null) return;
                            var name = Lang.Text(
                                "Link.Lobby.WorldNameFormat",
                                ping.Description,
                                ping.Version.Name,
                                info.Address.Port);
                            Dispatcher.UIThread.Post(() =>
                            {
                                Worlds.Add(new FoundWorldItem(name, info.Address.Port));
                                OnPropertyChanged(nameof(WorldsEmptyVisible));
                            });
                        }
                        catch (Exception ex)
                        {
                            LogWrapper.Warn(ex, "Ipv6Worlds", $"Ping 端口 {info.Address.Port} 失败");
                        }
                    }));
                listener.OnReceive += handler;
                listener.Start();
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
                listener.OnReceive -= handler;
            }, ct);
        }
        catch (OperationCanceledException)
        {
            // 页面离开或主动取消
        }
        finally
        {
            _scanning = false;
            IsScanning = false;
        }
    }

    public void UseWorld(FoundWorldItem world)
    {
        Port = world.Port.ToString();
    }

    private void _LoadCache()
    {
        try
        {
            var json = States.Link.Ipv6ProbeCache;
            if (string.IsNullOrEmpty(json)) return;
            var cache = JsonSerializer.Deserialize<ProbeCache>(json);
            if (cache is null || string.IsNullOrEmpty(cache.Address)) return;

            if (Addresses.Count == 0)
            {
                Addresses.Add(new Ipv6AddressItem(
                    cache.Address, cache.InterfaceName ?? "", true, true, 0, null));
                OnPropertyChanged(nameof(AddressListVisible));
                OnPropertyChanged(nameof(AddressListEmptyVisible));
            }
            SelectedAddress = Addresses.FirstOrDefault(a => a.Address == cache.Address);
            FirewallAllowed = cache.FirewallAllowed;
            Conclusion = cache.FirewallAllowed
                ? Ipv6Conclusion.Usable
                : Ipv6Conclusion.FirewallPending;
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Ipv6Probe", "读取 IPv6 检测缓存失败");
        }
    }

    private void _SaveCache(Ipv6AddressProbe? best, bool firewallAllowed)
    {
        try
        {
            States.Link.Ipv6ProbeCache = best is null
                ? string.Empty
                : JsonSerializer.Serialize(new ProbeCache(
                    best.Address.ToString(),
                    best.InterfaceName,
                    DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    firewallAllowed));
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Ipv6Probe", "写入 IPv6 检测缓存失败");
        }
    }

    private sealed record ProbeCache(
        string Address,
        string? InterfaceName,
        long UnixTime,
        bool FirewallAllowed);
}