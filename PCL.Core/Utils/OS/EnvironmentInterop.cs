using System;
using PCL.Core.Logging;
using PCL.Core.Utils.Exts;

namespace PCL.Core.Utils.OS;

public static partial class EnvironmentInterop
{
    private const string LogModule = "Environment";

    /// <summary>
    /// 读取环境变量并使用 <see cref="StringExtension.Convert{T}"/> 将其转换为指定类型并写入目标引用。
    /// </summary>
    /// <param name="key">环境变量名</param>
    /// <param name="target">需要写入的目标引用 (不存在该环境变量或转换失败时不会写入)</param>
    /// <param name="detailLog">是否在日志中输出变量值</param>
    /// <typeparam name="TValue">目标引用的类型</typeparam>
    /// <returns>是否成功写入目标引用</returns>
    public static bool ReadVariable<TValue>(string key, ref TValue target, bool detailLog = true)
    {
        var envValue = Environment.GetEnvironmentVariable(key);
        if (envValue is null) return false;
        var valueLog = detailLog ? $" = {envValue}" : string.Empty;
        LogWrapper.Debug(LogModule, $"读取到环境变量 {key}{valueLog}");
        var value = envValue.Convert<TValue>();
        if (value is null)
        {
            LogWrapper.Warn(LogModule, $"环境变量 {key} 类型转换失败");
            return false;
        }
        target = value;
        return true;
    }

    /// <summary>
    /// 读取密钥：编译期注入优先，其次读取本地 <c>secrets.json</c>，最后按需读取环境变量。
    /// 本地密钥文件使发布版无需在构建时注入密钥即可完成正版登录等操作。
    /// </summary>
    public static string? GetSecret(string key, bool readEnv = true, bool readEnvDebugOnly = false)
    {
        if (SecretDictionary.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            return value;

        if (LocalSecrets.TryGet(key, out var local) && !string.IsNullOrWhiteSpace(local))
        {
            SecretDictionary[key] = local;
            return local;
        }

        if (!readEnv) return null;
#if !DEBUG
        if (readEnvDebugOnly) return null;
#endif
        if (!ReadVariable($"PCL_{key}", ref value, false)) return null;
        SecretDictionary[key] = value;
        return value;
    }
    
    /// <summary>
    /// 获取当前操作系统名称。
    /// </summary>
    /// <returns>本分支只有 Windows，返回 "windows"。</returns>
    public static string GetCurrentOsName() => "windows";
}
