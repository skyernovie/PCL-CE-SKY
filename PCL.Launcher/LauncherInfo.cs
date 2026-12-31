namespace PCL;

/// <summary>
/// PCL-CE-SKY 地址常量。启动器介绍页为 https://bomod.cn/pclsky（本版的用途与来源介绍，不是启动器界面主页），
/// 更新检查地址由该域名扩展而来：https://bomod.cn/pclsky/latest.json。
/// </summary>
public static class LauncherInfo
{
    public const string HomeUrl = "https://bomod.cn/pclsky";

    public const string LatestJsonPath = "/latest.json";

    /// <summary>PCL（龙猫）下载地址。</summary>
    public const string OfficialPclUrl = "https://meloong.com/PCL";

    /// <summary>PCL-CE 社区版 GitHub 仓库地址。</summary>
    public const string GitHubRepoUrl = "https://github.com/PCL-Community/PCL-CE";

    public const string UpdateCheckUrl = OnlineUpdateService.CheckUrl;

    /// <summary>主播网站。</summary>
    public const string StreamerUrl = "https://skyernovie.cn/";

    /// <summary>GitHub 发布页。在线更新不支持自动替换，新版本需到此手动下载。</summary>
    public const string ReleasesUrl = "https://github.com/skyernovie/PCL-CE-SKY/releases/latest";

    /// <summary>主播昵称。</summary>
    public const string StreamerName = "天真SkyerNovie";
}