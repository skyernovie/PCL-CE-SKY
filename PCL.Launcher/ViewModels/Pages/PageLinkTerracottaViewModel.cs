using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PCL.Core.App.Localization;
using PCL.Core.Link.Terracotta;
using PCL.Core.Logging;
using PCL.Core.Minecraft.Profile;
using PCL.Core.ViewModel;

namespace PCL;

/// <summary>陶瓦联机页视图模型：驱动官方核心的安装、开房、加入与状态轮询。</summary>
public partial class PageLinkTerracottaViewModel : ViewModelBase
{
    private CancellationTokenSource? _cts;
    private DispatcherTimer? _timer;
    private bool _polling;
    private long _lastIndex = -1;

    [ObservableProperty] public partial string PlayerName { get; set; } = "";

    [ObservableProperty] public partial string RoomCodeInput { get; set; } = "";

    [ObservableProperty] public partial string StatusText { get; set; } = "";

    [ObservableProperty] public partial bool IsWorking { get; set; }

    partial void OnIsWorkingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanCreate));
        OnPropertyChanged(nameof(CanJoin));
        OnPropertyChanged(nameof(CanLeave));
    }

    partial void OnRoomCodeInputChanged(string value)
    {
        OnPropertyChanged(nameof(CanJoin));
    }

    [ObservableProperty] public partial double Progress { get; set; }

    [ObservableProperty] public partial bool IsProgressVisible { get; set; }

    [ObservableProperty] public partial string RoomCode { get; set; } = "";

    [ObservableProperty] public partial string DirectUrl { get; set; } = "";

    [ObservableProperty] public partial bool IsRoomCardVisible { get; set; }

    [ObservableProperty] public partial bool ErrorVisible { get; set; }

    [ObservableProperty] public partial bool DirectUrlVisible { get; set; }

    [ObservableProperty] public partial string CoreVersionText { get; set; } = "";

    partial void OnDirectUrlChanged(string value) => DirectUrlVisible = value.Length > 0;

    public ObservableCollection<string> Members { get; } = [];

    public bool CanCreate => !IsWorking;

    public bool CanJoin => !IsWorking && RoomCodeInput.Trim().Length > 0;

    public bool CanLeave => !IsWorking && IsRoomCardVisible;

    public string MemberCountText => Lang.Text("Link.Terracotta.Members.Count", Members.Count);

    /// <summary>页面进入时调用：若核心已存在则接管并开始轮询。</summary>
    public void Reload()
    {
        if (string.IsNullOrWhiteSpace(PlayerName))
            PlayerName = ProfileService.Current?.UserName ?? "";

        if (TerracottaService.IsConnected)
        {
            _StartPolling();
            return;
        }

        if (TerracottaInstaller.IsInstalled)
            _ = ConnectAsync();
        else
            StatusText = Lang.Text("Link.Terracotta.Status.Waiting");
    }

    /// <summary>页面离开时调用：停止轮询但保留房间，避免切换页面导致退房。</summary>
    public void StopPolling()
    {
        _timer?.Stop();
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    public async Task CreateRoomAsync()
    {
        if (IsWorking) return;
        await _RunAsync(client => client.StartHostAsync(_PlayerName(), null));
    }

    public async Task JoinRoomAsync()
    {
        if (IsWorking || RoomCodeInput.Trim().Length == 0) return;
        var code = RoomCodeInput.Trim();
        await _RunAsync(client => client.JoinAsync(code, _PlayerName()));
    }

    public async Task LeaveRoomAsync()
    {
        var client = await _GetClientAsync().ConfigureAwait(true);
        if (client is null) return;

        try
        {
            IsWorking = true;
            await client.LeaveAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Terracotta", "离开房间失败");
            StatusText = Lang.Text("Link.Terracotta.Status.Exception", ex.Message);
        }
        finally
        {
            IsWorking = false;
            await PollOnceAsync().ConfigureAwait(true);
        }
    }

    private string _PlayerName() =>
        string.IsNullOrWhiteSpace(PlayerName)
            ? Lang.Text("Link.Terracotta.Player.Default")
            : PlayerName.Trim();

    private async Task _RunAsync(Func<TerracottaClient, Task> action)
    {
        try
        {
            IsWorking = true;
            Error = "";
            ErrorVisible = false;
            var client = await _GetClientAsync().ConfigureAwait(true);
            if (client is null) return;

            await action(client).ConfigureAwait(true);
            _StartPolling();
            await PollOnceAsync().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            StatusText = Lang.Text("Link.Terracotta.Status.Waiting");
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Terracotta", "陶瓦联机操作失败");
            Error = ex.Message;
            ErrorVisible = true;
        }
        finally
        {
            IsWorking = false;
            IsProgressVisible = false;
        }
    }

    private async Task<TerracottaClient?> _GetClientAsync()
    {
        if (TerracottaService.IsConnected) return _Client;

        StatusText = Lang.Text("Link.Terracotta.Status.Connecting");
        IsProgressVisible = true;
        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        try
        {
            var progress = new Progress<double>(value =>
            {
                Progress = value * 100;
                StatusText = Lang.Text("Link.Terracotta.Status.Installing", value);
            });
            _Client = await TerracottaService.ConnectAsync(progress, _cts.Token).ConfigureAwait(true);
            CoreVersionText = Lang.Text("Link.Terracotta.Credit.Version", TerracottaService.CoreVersion ?? "—");
            return _Client;
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Terracotta", "启动陶瓦核心失败");
            Error = ex.Message;
            ErrorVisible = true;
            StatusText = Lang.Text("Link.Terracotta.Status.Unavailable");
            return null;
        }
        finally
        {
            IsProgressVisible = false;
        }
    }

    private TerracottaClient? _Client;

    private async Task ConnectAsync()
    {
        IsWorking = true;
        try
        {
            if (await _GetClientAsync().ConfigureAwait(true) is not null)
            {
                _StartPolling();
                await PollOnceAsync().ConfigureAwait(true);
            }
        }
        finally
        {
            IsWorking = false;
            IsProgressVisible = false;
        }
    }

    private void _StartPolling()
    {
        if (_timer is not null)
        {
            if (!_timer.IsEnabled) _timer.Start();
            return;
        }

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _timer.Tick += (_, _) => _ = PollOnceAsync();
        _timer.Start();
    }

    /// <summary>轮询一次房间状态；忽略序号未增长的过期响应。</summary>
    public async Task PollOnceAsync()
    {
        if (_polling || !TerracottaService.IsConnected) return;
        _polling = true;
        try
        {
            var snapshot = await TerracottaService.GetStateAsync().ConfigureAwait(true);
            if (snapshot is null || snapshot.Index < _lastIndex) return;
            _lastIndex = snapshot.Index;
            _Apply(snapshot);
        }
        catch (Exception ex)
        {
            LogWrapper.Debug("Terracotta", $"读取陶瓦状态失败：{ex.Message}");
        }
        finally
        {
            _polling = false;
        }
    }

    private void _Apply(TerracottaSnapshot snapshot)
    {
        RoomCode = snapshot.Room ?? "";
        DirectUrl = snapshot.Url ?? "";
        IsRoomCardVisible = RoomCode.Length > 0 || DirectUrl.Length > 0;

        Members.Clear();
        foreach (var profile in snapshot.Profiles)
            Members.Add(profile.IsHost ? $"{profile.Name}（{Lang.Text("Link.Terracotta.Members.Host")}）" : profile.Name);
        OnPropertyChanged(nameof(MemberCountText));

        StatusText = snapshot.Phase switch
        {
            TerracottaPhase.Waiting => Lang.Text("Link.Terracotta.Status.Waiting"),
            TerracottaPhase.HostScanning => Lang.Text("Link.Terracotta.Status.HostScanning"),
            TerracottaPhase.HostStarting => Lang.Text("Link.Terracotta.Status.HostStarting"),
            TerracottaPhase.HostOk => Lang.Text("Link.Terracotta.Status.HostOk"),
            TerracottaPhase.GuestConnecting => Lang.Text("Link.Terracotta.Status.GuestConnecting"),
            TerracottaPhase.GuestStarting => Lang.Text(
                "Link.Terracotta.Status.GuestStarting",
                snapshot.Difficulty ?? "UNKNOWN"),
            TerracottaPhase.GuestOk => Lang.Text("Link.Terracotta.Status.GuestOk"),
            TerracottaPhase.Exception => Lang.Text(
                $"Link.Terracotta.Exception.{snapshot.ExceptionType ?? 0}"),
            _ => Lang.Text("Link.Terracotta.Status.Waiting")
        };

        OnPropertyChanged(nameof(CanLeave));
    }
}
