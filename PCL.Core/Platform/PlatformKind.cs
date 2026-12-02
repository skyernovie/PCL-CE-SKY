namespace PCL.Core.Platform;

/// <summary>当前运行平台。仅用于显示、日志和组合根选择，不参与业务分支。</summary>
public enum PlatformKind
{
    Windows,
    // 仅用于 EasyTier 依赖包解析；本分支运行时仍仅支持 Windows。
    Linux,
    MacOs
}
