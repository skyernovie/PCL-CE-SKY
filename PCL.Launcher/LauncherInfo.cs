namespace PCL;

/// <summary>
/// PCL-CE-SKY 地址常量。主页与更新检查地址都由主页域名扩展而来：
/// 主页 https://bomod.cn/pclsky，更新检查 https://bomod.cn/pclsky/latest.json。
/// </summary>
public static class LauncherInfo
{
    public const string HomeUrl = "https://bomod.cn/pclsky";

    public const string LatestJsonPath = "/latest.json";

    public const string UpdateCheckUrl = HomeUrl + LatestJsonPath;

    /// <summary>主播网站。</summary>
    public const string StreamerUrl = "https://skyernovie.cn/";

    /// <summary>主播昵称。</summary>
    public const string StreamerName = "天真SkyerNovie";
}
