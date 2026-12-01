using System.Net.Http;
using System.Text.Json;
using Avalonia.Threading;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Navigation;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Setup;

/// <summary>
/// 更新页：只做最简在线更新检查 —— 读取介绍页域名下的 latest.json 并对比版本号，有新版本时提示前往 GitHub 手动下载（不支持自动替换）。
/// 主页打不开即视为没有在线更新，提示发送日志到作者邮箱。
/// </summary>
public partial class PageSetupUpdate : MyPageRight
{
    public PageSetupUpdate()
    {
        InitializeComponent();
        Current = this;
        PanScroll = PanBack;

        TxtVersion.Text = Lang.Text(
            "Setup.Update.Disabled.Current",
            LauncherCommon.VersionBaseName,
            LauncherCommon.VersionCode);
        TxtAddress.Text = LauncherInfo.UpdateCheckUrl;
        BtnCheck.Click += (_, _) => CheckUpdate();
        BtnHome.Click += (_, _) => Basics.OpenPath(LauncherInfo.ReleasesUrl);
    }

    public static PageSetupUpdate? Current { get; private set; }

    /// <summary>在线更新流程不再展示按钮，保留该入口避免更新流程调用时报错。</summary>
    public void SetUpdateButton(string textKey, bool enabled, params object?[] args)
    {
        if (!Dispatcher.UIThread.CheckAccess())
            Dispatcher.UIThread.Post(() => SetUpdateButton(textKey, enabled, args));
    }

    private async void CheckUpdate(object? sender = null)
    {
        BtnCheck.IsEnabled = false;
        TxtStatus.Text = Lang.Text("Setup.Update.Channel.Checking");
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            var json = await http.GetStringAsync(LauncherInfo.UpdateCheckUrl);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var version = root.TryGetProperty("version", out var v) ? v.GetString() ?? "" : "";
            var versionCode = root.TryGetProperty("versionCode", out var c) && c.ValueKind == JsonValueKind.Number
                ? c.GetInt32()
                : 0;
            TxtStatus.Text = versionCode > LauncherCommon.VersionCode
                ? Lang.Text("Setup.Update.Channel.NewVersion", version, versionCode)
                : Lang.Text("Setup.Update.Channel.UpToDate");
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex.Message, LauncherLogLevel.Debug);
            TxtStatus.Text = Lang.Text("Setup.Update.Channel.Failed");
        }
        finally
        {
            BtnCheck.IsEnabled = true;
        }
    }

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        PanBack.ScrollToHome();
    }

    public override void OnNavigatedFrom()
    {
    }
}
