using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using PCL.Core.Logging;
using PCL.Core.Minecraft;

namespace PCL.Platform;

/// <summary>防火墙检查结果。</summary>
/// <param name="JavaInboundAllowed">Java 入站是否已被放行（存在启用的允许规则，或默认入站策略为允许）。</param>
/// <param name="DefaultOutboundBlocked">默认出站策略是否被改为阻止（罕见，需要提示）。</param>
/// <param name="CoveredPrograms">已被规则覆盖的 Java 可执行文件路径。</param>
public sealed record FirewallCheckResult(
    bool JavaInboundAllowed,
    bool DefaultOutboundBlocked,
    IReadOnlyList<string> CoveredPrograms);

/// <summary>修复结果。</summary>
public enum FirewallFixOutcome
{
    Fixed,
    CancelledByUser,
    Failed
}

/// <summary>
/// Windows 防火墙检查与一键放行：替用户完成 Java 出入站规则设置，
/// 检测通过时用户无需手动接触防火墙。
/// </summary>
public static class WindowsIpv6FirewallService
{
    private const string RuleNamePrefix = "PCL CE Minecraft IPv6";

    /// <summary>检查 Java 入站规则与默认策略。用 PowerShell cmdlet 解析，避免 netsh 输出本地化问题。</summary>
    public static async Task<FirewallCheckResult> CheckAsync(CancellationToken ct = default)
    {
        var covered = new List<string>();
        var defaultInboundAllow = false;
        var defaultOutboundBlock = false;

        try
        {
            var profileOutput = await _RunPowerShellAsync(
                "Get-NetFirewallProfile | ForEach-Object { \"$($_.Name)|$($_.Enabled)|$($_.DefaultInboundAction)|$($_.DefaultOutboundAction)\" }",
                ct);
            foreach (var line in profileOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = line.Trim().Split('|');
                if (parts.Length < 4 || !string.Equals(parts[1], "True", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (string.Equals(parts[2], "Allow", StringComparison.OrdinalIgnoreCase))
                    defaultInboundAllow = true;
                if (string.Equals(parts[3], "Block", StringComparison.OrdinalIgnoreCase))
                    defaultOutboundBlock = true;
            }

            var ruleOutput = await _RunPowerShellAsync(
                "Get-NetFirewallRule -Direction Inbound -Action Allow -Enabled True "
                + "| Get-NetFirewallApplicationFilter "
                + "| Where-Object { $_.Program -like '*java*.exe' } "
                + "| Select-Object -ExpandProperty Program",
                ct);
            foreach (var line in ruleOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var program = line.Trim();
                if (program.EndsWith("java.exe", StringComparison.OrdinalIgnoreCase)
                    || program.EndsWith("javaw.exe", StringComparison.OrdinalIgnoreCase))
                    covered.Add(program);
            }
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Ipv6Firewall", "读取防火墙规则失败");
        }

        return new FirewallCheckResult(
            defaultInboundAllow || covered.Count > 0,
            defaultOutboundBlock,
            covered);
    }

    /// <summary>
    /// 为本机所有已识别的 Java 添加入站+出站允许规则（提权执行 netsh）。
    /// 命令参数全部来自本机 Java 扫描结果，不拼接用户输入。
    /// </summary>
    public static async Task<FirewallFixOutcome> FixAsync(CancellationToken ct = default)
    {
        var programs = _CollectJavaPrograms();
        if (programs.Count == 0)
        {
            LogWrapper.Warn("Ipv6Firewall", "未找到任何 Java 可执行文件，无法添加防火墙规则");
            return FirewallFixOutcome.Failed;
        }

        var script = new StringBuilder();
        foreach (var program in programs)
        {
            var escaped = program.Replace("\"", "");
            script.AppendLine(
                $"netsh advfirewall firewall add rule name=\"{RuleNamePrefix} (In)\" dir=in action=allow program=\"{escaped}\" enable=yes profile=any");
            script.AppendLine(
                $"netsh advfirewall firewall add rule name=\"{RuleNamePrefix} (Out)\" dir=out action=allow program=\"{escaped}\" enable=yes profile=any");
        }

        var scriptPath = Path.Combine(Path.GetTempPath(), $"pcl-ipv6-firewall-{Guid.NewGuid():N}.cmd");
        try
        {
            await File.WriteAllTextAsync(scriptPath, script.ToString(), Encoding.UTF8, ct);
            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/d /c \"\"{scriptPath}\"\"",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using var process = Process.Start(psi);
            if (process is null)
                return FirewallFixOutcome.Failed;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(120));
            await process.WaitForExitAsync(timeout.Token);
            return process.ExitCode == 0 ? FirewallFixOutcome.Fixed : FirewallFixOutcome.Failed;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return FirewallFixOutcome.CancelledByUser;
        }
        catch (OperationCanceledException)
        {
            return FirewallFixOutcome.Failed;
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Ipv6Firewall", "提权执行防火墙修复失败");
            return FirewallFixOutcome.Failed;
        }
        finally
        {
            try { File.Delete(scriptPath); }
            catch { /* 临时脚本清理失败不影响结果 */ }
        }
    }

    private static List<string> _CollectJavaPrograms()
    {
        var programs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var entry in JavaService.JavaManager.GetSortedJavaList())
            {
                var installation = entry.Installation;
                if (File.Exists(installation.JavaExePath))
                    programs.Add(installation.JavaExePath);
                if (installation.JavawExePath is { } javaw && File.Exists(javaw))
                    programs.Add(javaw);
            }
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Ipv6Firewall", "枚举 Java 安装失败");
        }
        return [.. programs];
    }

    private static async Task<string> _RunPowerShellAsync(string command, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -NonInteractive -Command \"{command.Replace("\"", "\\\"")}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8
        };
        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("无法启动 PowerShell");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var output = await process.StandardOutput.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        return output;
    }
}