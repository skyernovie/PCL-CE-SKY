using System.Net.Http;
using Avalonia.Interactivity;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Navigation;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Setup;

/// <summary>
/// 更新页：读取服务器 latest.json 判断是否有新版本，可下载、校验并替换当前 exe。
/// 规则见《更新服务对接说明》：只比 versionCode；404 视为暂无在线更新；下载后必须校验 size 与 sha256。
/// </summary>
public partial class PageSetupUpdate : MyPageRight
{
    private OnlineUpdateManifest? _manifest;
    private CancellationTokenSource? _downloadCts;

    public PageSetupUpdate()
    {
        InitializeComponent();
        Current = this;
        PanScroll = PanBack;

        RefreshVersionText();
        ResetServerInfo();
        TxtStatus.Text = "";

        BtnCheck.Click += BtnCheck_Click;
        BtnDownload.Click += BtnDownload_Click;
        BtnRestart.Click += BtnRestart_Click;
        BtnHome.Click += (_, _) => Basics.OpenPath(LauncherInfo.HomeUrl);
        TxtNoticeCe.Text = Lang.Text("Setup.Update.Notice.CeLine", LauncherInfo.GitHubRepoUrl);
        BtnNoticeOfficialPcl.Click += (_, _) => Basics.OpenPath(LauncherInfo.OfficialPclUrl);
        BtnNoticeCeGitHub.Click += (_, _) => Basics.OpenPath(LauncherInfo.GitHubRepoUrl);

        switch (Config.Update.UpdateCheckFrequency)
        {
            case LauncherUpdateCheckFrequency.Biweekly:
                BtnFrequencyBiweekly.Checked = true;
                break;
            case LauncherUpdateCheckFrequency.Never:
                BtnFrequencyNever.Checked = true;
                break;
            default:
                BtnFrequencyStartup.Checked = true;
                break;
        }

        BtnFrequencyStartup.Check += (_, _) =>
            SetFrequency(LauncherUpdateCheckFrequency.EveryStartup);
        BtnFrequencyBiweekly.Check += (_, _) =>
            SetFrequency(LauncherUpdateCheckFrequency.Biweekly);
        BtnFrequencyNever.Check += (_, _) =>
            SetFrequency(LauncherUpdateCheckFrequency.Never);
    }

    private static void SetFrequency(LauncherUpdateCheckFrequency frequency)
    {
        if (Config.Update.UpdateCheckFrequency == frequency)
            return;

        Config.Update.UpdateCheckFrequency = frequency;
        LauncherCommon.Log($"[Update] 自动检查更新频率改为：{frequency}");
    }

    public static PageSetupUpdate? Current { get; private set; }

    private static string _VersionText()
    {
        return Lang.Text(
            "Setup.Update.Info.VersionFormat",
            LauncherCommon.VersionBaseName,
            LauncherCommon.VersionCode);
    }

    private void RefreshVersionText()
    {
        TxtVersion.Text = _VersionText();
    }

    /// <summary>清空服务器版本、更新包大小与发布时间。</summary>
    private void ResetServerInfo()
    {
        TxtLatest.Text = Lang.Text("Setup.Update.Info.Unknown");
        TxtSize.Text = Lang.Text("Setup.Update.Info.Unknown");
        TxtPublished.Text = Lang.Text("Setup.Update.Info.Unknown");
    }

    private void ShowServerInfo(OnlineUpdateManifest manifest)
    {
        TxtLatest.Text = Lang.Text("Setup.Update.Info.VersionFormat", manifest.Version, manifest.VersionCode);
        TxtSize.Text = manifest.Size > 0
            ? Lang.FileSize(manifest.Size)
            : Lang.Text("Setup.Update.Info.Unknown");
        TxtPublished.Text = FormatPublishedAt(manifest.PublishedAt);
    }

    private static string FormatPublishedAt(string publishedAt)
    {
        if (string.IsNullOrWhiteSpace(publishedAt))
            return Lang.Text("Setup.Update.Info.Unknown");
        return DateTimeOffset.TryParse(publishedAt, out var time)
            ? Lang.Date(time.ToLocalTime())
            : publishedAt;
    }

    /// <summary>在线更新流程不再展示按钮，保留该入口避免更新流程调用时报错。</summary>
    public void SetUpdateButton(string textKey, bool enabled, params object?[] args)
    {
    }

    private async void BtnCheck_Click(object? sender, RoutedEventArgs e)
    {
        BtnCheck.IsEnabled = false;
        BtnDownload.IsVisible = false;
        BtnDownload.IsEnabled = true;
        BtnRestart.IsVisible = false;
        CardChangelog.IsVisible = false;
        BarProgress.IsVisible = false;
        _manifest = null;
        ResetServerInfo();
        TxtStatus.Text = Lang.Text("Setup.Update.Auto.Checking");

        try
        {
            var result = await OnlineUpdateService.CheckAsync(LauncherInfo.UpdateCheckUrl);
            switch (result.State)
            {
                case OnlineUpdateState.NoRelease:
                    TxtStatus.Text = Lang.Text("Setup.Update.Auto.NoRelease");
                    return;
                case OnlineUpdateState.NetworkError:
                case OnlineUpdateState.InvalidData:
                    if (!string.IsNullOrWhiteSpace(result.Message))
                        LauncherCommon.Log($"[Update] 检查更新失败：{result.Message}", LauncherLogLevel.Debug);
                    TxtStatus.Text = Lang.Text("Setup.Update.Auto.CheckFailed");
                    return;
            }

            var manifest = result.Manifest!;
            ShowServerInfo(manifest);
            if (manifest.VersionCode <= LauncherCommon.VersionCode)
            {
                TxtStatus.Text = Lang.Text("Setup.Update.Auto.UpToDate");
                return;
            }

            _manifest = manifest;
            TxtStatus.Text = Lang.Text("Setup.Update.Auto.NewVersion", manifest.Version, manifest.VersionCode);

            var changelog = manifest.Changelog;
            if (string.IsNullOrWhiteSpace(changelog) && !string.IsNullOrWhiteSpace(manifest.ChangelogUrl))
                changelog = await FetchChangelogAsync(manifest.ChangelogUrl);
            TxtChangelog.Text = string.IsNullOrWhiteSpace(changelog)
                ? Lang.Text("Setup.Update.Changelog.Unavailable")
                : changelog;
            CardChangelog.IsVisible = true;
            BtnDownload.IsVisible = true;
        }
        finally
        {
            BtnCheck.IsEnabled = true;
        }
    }

    private async void BtnDownload_Click(object? sender, RoutedEventArgs e)
    {
        if (_manifest is null)
            return;

        BtnDownload.IsEnabled = false;
        BtnCheck.IsEnabled = false;
        BarProgress.IsVisible = true;
        BarProgress.Value = 0;
        TxtStatus.Text = Lang.Text("Setup.Update.Auto.Downloading", "0%");

        var progress = new Progress<double>(value =>
        {
            BarProgress.Value = value * 100;
            TxtStatus.Text = Lang.Text("Setup.Update.Auto.Downloading", value.ToString("P0"));
        });

        _downloadCts = new CancellationTokenSource();
        try
        {
            var path = await OnlineUpdateService.DownloadAsync(_manifest, progress, _downloadCts.Token);
            TxtStatus.Text = Lang.Text("Setup.Update.Auto.Verifying");

            OnlineUpdateService.Apply(path);
            BarProgress.Value = 100;
            BtnDownload.IsVisible = false;
            TxtStatus.Text = Lang.Text("Setup.Update.Auto.Ready");
            BtnRestart.IsVisible = true;
        }
        catch (InvalidDataException ex)
        {
            LauncherCommon.Log($"[Update] 校验失败：{ex.Message}", LauncherLogLevel.Normal);
            TxtStatus.Text = Lang.Text("Setup.Update.Auto.VerifyFailed");
        }
        catch (HttpRequestException ex)
        {
            LauncherCommon.Log($"[Update] 下载失败：{ex.Message}", LauncherLogLevel.Normal);
            TxtStatus.Text = Lang.Text("Setup.Update.Auto.DownloadFailed", ex.Message);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log($"[Update] 替换失败：{ex.Message}", LauncherLogLevel.Normal);
            TxtStatus.Text = Lang.Text("Setup.Update.Auto.ApplyFailed", ex.Message);
        }
        finally
        {
            _downloadCts?.Dispose();
            _downloadCts = null;
            BtnDownload.IsEnabled = true;
            BtnCheck.IsEnabled = true;
        }
    }

    private void BtnRestart_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            OnlineUpdateService.Restart();
        }
        catch (Exception ex)
        {
            LauncherCommon.Log($"[Update] 重启失败：{ex.Message}", LauncherLogLevel.Normal);
            TxtStatus.Text = Lang.Text("Setup.Update.Auto.ApplyFailed", ex.Message);
            return;
        }

        UpdateUi.Current?.ExitApplication(true);
    }

    private static async Task<string> FetchChangelogAsync(string url)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            return await http.GetStringAsync(url);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log($"[Update] 读取更新日志失败：{ex.Message}", LauncherLogLevel.Debug);
            return "";
        }
    }

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        PanBack.ScrollToHome();
        RefreshVersionText();
    }

    public override void OnNavigatedFrom()
    {
    }
}