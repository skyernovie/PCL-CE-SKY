using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using PCL.Core.Logging;
using System.Xml.Linq;

namespace PCL.Core.App.Localization;

/// <summary>
/// 用户导入的自定义语言文件。文件格式与内置语言文件一致（ResourceDictionary），
/// 其中的键会覆盖当前语言文案，文件里没有的键继续回退到内置语言。
/// </summary>
public static class CustomLanguage
{
    private static readonly object _Lock = new();
    private static readonly XNamespace _XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static Dictionary<string, string>? _Overrides;
    private static bool _Loaded;

    /// <summary>自定义语言文件所在目录。</summary>
    public static string DirectoryPath => Path.Combine(Paths.Data, "Languages");

    /// <summary>自定义语言文件路径。</summary>
    public static string FilePath => Path.Combine(DirectoryPath, "Custom.axaml");

    /// <summary>是否已启用自定义语言。</summary>
    public static bool IsActive { get; private set; }

    /// <summary>尝试获取自定义语言中的文案，未导入或键不存在时返回 <see langword="false" />。</summary>
    public static bool TryGetText(string key, out string text)
    {
        EnsureLoaded();
        var overrides = _Overrides;
        if (overrides is not null && overrides.TryGetValue(key, out var value))
        {
            text = value;
            return true;
        }

        text = "";
        return false;
    }

    /// <summary>重新读取自定义语言文件，文件不存在时视为未启用。</summary>
    public static void Reload()
    {
        lock (_Lock)
        {
            _Loaded = true;
            _Overrides = null;
            IsActive = false;
            try
            {
                if (!File.Exists(FilePath)) return;
                _Overrides = Parse(FilePath);
                IsActive = _Overrides.Count > 0;
            }
            catch (Exception ex)
            {
                LogWrapper.Warn("Localization", $"读取自定义语言文件失败：{ex.Message}");
            }
        }
    }

    /// <summary>导入自定义语言文件，格式无效时抛出异常且不会覆盖原文件。</summary>
    public static void Import(string sourcePath)
    {
        var overrides = Parse(sourcePath);
        Directory.CreateDirectory(DirectoryPath);
        File.Copy(sourcePath, FilePath, true);
        lock (_Lock)
        {
            _Overrides = overrides;
            _Loaded = true;
            IsActive = true;
        }

        LogWrapper.Info("Localization", $"已导入自定义语言文件：{sourcePath}");
    }

    /// <summary>删除已导入的自定义语言文件。</summary>
    public static void Remove()
    {
        if (File.Exists(FilePath))
            File.Delete(FilePath);
        lock (_Lock)
        {
            _Overrides = null;
            _Loaded = true;
            IsActive = false;
        }
    }

    private static void EnsureLoaded()
    {
        if (_Loaded) return;
        Reload();
    }

    private static Dictionary<string, string> Parse(string path)
    {
        var document = XDocument.Load(path);
        var root = document.Root;
        if (root is null || !root.Name.LocalName.Equals("ResourceDictionary", StringComparison.Ordinal))
            throw new InvalidDataException("不是有效的语言文件。");

        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var element in root.Elements())
        {
            var key = element.Attribute(_XamlNamespace + "Key")?.Value;
            if (string.IsNullOrWhiteSpace(key)) continue;
            result[key] = element.Value;
        }

        if (result.Count == 0)
            throw new InvalidDataException("语言文件中没有任何文本。");
        return result;
    }
}
