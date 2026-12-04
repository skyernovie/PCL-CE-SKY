using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using PCL.Core.App;
using PCL.Core.Logging;

namespace PCL.Core.Utils.OS;

/// <summary>
/// 本地密钥文件 <c>secrets.json</c>：发行构建无需在编译期注入密钥，
/// 可直接在 <see cref="Paths.SharedData" /> 下维护 Microsoft OAuth Client ID 等凭据。
/// 文件为扁平 JSON 对象，键名与 <see cref="EnvironmentInterop.GetSecret" /> 的 <c>key</c> 一致（不带 <c>PCL_</c> 前缀）。
/// </summary>
public static class LocalSecrets
{
    private const string FileName = "secrets.json";
    private const string LogModule = "Environment";
    private static readonly object _Lock = new();
    private static Dictionary<string, string>? _cache;

    /// <summary>密钥文件完整路径。<see cref="Paths.SharedData" /> 尚未就绪时可能抛出异常。</summary>
    public static string FilePath => Path.Combine(Paths.SharedData, FileName);

    /// <summary>从密钥文件读取指定键；文件不存在、格式错误或值为空时返回 <see langword="false" />。</summary>
    public static bool TryGet(string key, out string? value)
    {
        value = null;
        var map = _Load();
        return map.TryGetValue(key, out value) && !string.IsNullOrWhiteSpace(value);
    }

    private static Dictionary<string, string> _Load()
    {
        lock (_Lock)
        {
            if (_cache is not null) return _cache;

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var path = FilePath;
                if (File.Exists(path))
                    using (var document = JsonDocument.Parse(File.ReadAllText(path)))
                    {
                        if (document.RootElement.ValueKind == JsonValueKind.Object)
                            foreach (var property in document.RootElement.EnumerateObject())
                                if (property.Value.ValueKind == JsonValueKind.String)
                                    map[property.Name] = property.Value.GetString() ?? string.Empty;
                    }
            }
            catch (Exception ex)
            {
                LogWrapper.Warn(LogModule, $"读取本地密钥文件失败：{ex.Message}");
            }

            return _cache = map;
        }
    }
}
