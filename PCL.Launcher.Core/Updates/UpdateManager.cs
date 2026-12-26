using System.ComponentModel;
using System.Diagnostics;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.IO;
using PCL.Core.Utils;
using PCL.Core.Utils.OS;

namespace PCL;

public static class UpdateManager
{
    public static bool isUpdateWaitingRestart;

    public static Loading.LoaderTask<int, int> serverLoader =
        new(
            Lang.Text("Update.Service.PclCe"),
            _ => LoadOnlineInfo(),
            priority: ThreadPriority.BelowNormal);

    /// <summary>用服务器清单判断当前版本状态，供反馈与崩溃分析使用。</summary>
    public static UpdateEnums.VersionStatus GetVersionStatus()
    {
        try
        {
            var result = OnlineUpdateService.CheckAsync(OnlineUpdateService.CheckUrl)
                .GetAwaiter()
                .GetResult();
            if (result.State != OnlineUpdateState.Success || result.Manifest is null)
                return UpdateEnums.VersionStatus.Unknown;

            return result.Manifest.VersionCode > LauncherCommon.VersionCode
                ? UpdateEnums.VersionStatus.NotLatest
                : UpdateEnums.VersionStatus.Latest;
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(
                ex,
                Lang.Text("Update.Check.Failed"),
                LauncherLogLevel.Hint,
                userSummary: Lang.Text("Update.Check.Failed"));
            return UpdateEnums.VersionStatus.Unknown;
        }
    }

    public static void UpdateRestart(bool triggerRestartAndByEnd, bool triggerRestart = true)
    {
        try
        {
            var fileName = Path.Combine(
                LauncherPaths.ExecutableDirectory,
                "PCL",
                "Plain Craft Launcher Community Edition.exe");
            if (!File.Exists(fileName))
            {
                LauncherCommon.Log("[System] 更新失败：未找到更新文件");
                return;
            }

            // id old new restart
            var text =
                $"update {Environment.ProcessId} \"{Basics.ExecutablePath}\" \"{fileName}\" {(triggerRestart ? "true" : "false")}";
            LauncherCommon.Log("[System] 更新程序启动，参数：" + text);
            Process.Start(
                new ProcessStartInfo(fileName)
                {
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true,
                    Arguments = text
                });
            if (triggerRestartAndByEnd)
            {
                UpdateUi.Current?.ExitApplication(true);
                LauncherCommon.Log("[System] 已由于更新强制结束程序");
            }
        }
        catch (Win32Exception ex)
        {
            LauncherCommon.Log(ex, "自动更新时触发 Win32 错误，疑似被拦截");
            UpdateUi.Current?.ShowMessageBox(
                Lang.Text("Update.Error.UpdateBlockedMessage", LauncherPaths.ExecutableDirectory),
                Lang.Text("Update.Error.UpdateBlocked"),
                Lang.Text("Common.Action.Confirm"),
                "",
                "",
                true);
        }
    }

    private static void LoadOnlineInfo()
    {
        CheckOnlineUpdateOnStartup();
    }

    /// <summary>
    /// 按「设置 → 软件更新」里的频率，在后台静默检查一次服务器清单。
    /// 只在发现新版本时提示，不会自动下载或替换。
    /// </summary>
    public static void CheckOnlineUpdateOnStartup()
    {
        var frequency = Config.Update.UpdateCheckFrequency;
        if (frequency == LauncherUpdateCheckFrequency.Never)
        {
            LauncherCommon.Log("[Update] 更新设置: 不检查更新");
            return;
        }

        if (frequency == LauncherUpdateCheckFrequency.Biweekly && !IsBiweeklyCheckDue())
        {
            LauncherCommon.Log("[Update] 更新设置: 半个月检查一次，距上次检查未满半个月，本次跳过");
            return;
        }

        LauncherCommon.RunInNewThread(() =>
        {
            try
            {
                var result = OnlineUpdateService.CheckAsync(OnlineUpdateService.CheckUrl)
                    .GetAwaiter()
                    .GetResult();

                switch (result.State)
                {
                    case OnlineUpdateState.NoRelease:
                        LauncherCommon.Log("[Update] 启动检查：服务器暂无可用版本", LauncherLogLevel.Debug);
                        return;
                    case OnlineUpdateState.NetworkError:
                    case OnlineUpdateState.InvalidData:
                        // 网络异常不打扰用户，也不刷新检查时间，下次启动会重试
                        LauncherCommon.Log($"[Update] 启动检查失败：{result.Message}", LauncherLogLevel.Debug);
                        return;
                }

                States.System.UpdateLastCheck = DateTimeOffset.Now.ToString("O");

                var manifest = result.Manifest!;
                if (manifest.VersionCode <= LauncherCommon.VersionCode)
                    return;

                LauncherCommon.Log($"[Update] 启动检查发现新版本：{manifest.Version}（{manifest.VersionCode}）");
                LauncherCommon.RunInUi(() => UpdateUi.Current?.ShowMessageBox(
                    Lang.Text("Setup.Update.Auto.StartupFound", manifest.Version),
                    Lang.Text("Update.Title"),
                    Lang.Text("Update.Action"),
                    Lang.Text("Common.Action.Cancel"),
                    "",
                    false,
                    () => UpdateUi.Current?.NavigateSetupUpdate()));
            }
            catch (Exception ex)
            {
                LauncherCommon.Log($"[Update] 启动检查异常：{ex.Message}", LauncherLogLevel.Debug);
            }
        }, "Update-Check");
    }

    /// <summary>半个月检查一次时，判断距上次成功检查是否已满 15 天。</summary>
    private static bool IsBiweeklyCheckDue()
    {
        var last = States.System.UpdateLastCheck;
        if (string.IsNullOrWhiteSpace(last))
            return true;

        return !DateTimeOffset.TryParse(last, out var time)
            || DateTimeOffset.Now - time >= TimeSpan.FromDays(15);
    }

    /// <summary>展示社区版提示</summary>
    /// <param name="IsUpdate">是否为更新时启动</param>
    public static void ShowCeAnnounce()
    {
        UpdateUi.Current?.ShowMessageBox(
            Lang.Text("Update.CommunityNotice.Body"),
            Lang.Text("Update.CommunityNotice.Title"),
            Lang.Text("Update.CommunityNotice.Confirm"));
    }
}
