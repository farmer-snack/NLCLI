using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

using ClassIsland.Services;
using ClassIsland.Shared;

namespace ClassIsland.Services.Automation;

/// <summary>
/// fork 定制的自动化文本变量展开：支持时间类占位符与“变量调试”里的配置变量引用。
/// 语法：
///   {time} {date} {datetime} {user} {machine}
///   {{变量名}}  —— 读取 Settings 中同名配置变量（与「变量调试」页展示的是同一批变量）
/// 未知占位符原样保留，调用方无需担心破坏普通文本。
/// </summary>
internal static class ForkTextTemplateHelper
{
    private static readonly Regex VariablePattern = new(@"\{\{(\w+)\}\}", RegexOptions.Compiled);

    public static string Expand(string? template)
    {
        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        var now = DateTime.Now;
        var result = template
            .Replace("{time}", now.ToString("HH:mm:ss"), StringComparison.Ordinal)
            .Replace("{date}", now.ToString("yyyy-MM-dd"), StringComparison.Ordinal)
            .Replace("{datetime}", now.ToString("yyyy-MM-dd HH:mm:ss"), StringComparison.Ordinal)
            .Replace("{user}", Environment.UserName, StringComparison.Ordinal)
            .Replace("{machine}", Environment.MachineName, StringComparison.Ordinal);

        return VariablePattern.Replace(result, match =>
        {
            var name = match.Groups[1].Value;
            try
            {
                var property = SettingsService.GetPropertyInfoByName(name);
                if (property == null)
                {
                    return match.Value;
                }

                var settingsService = IAppHost.TryGetService<SettingsService>();
                if (settingsService == null)
                {
                    return match.Value;
                }

                var value = property.GetValue(settingsService.Settings);
                return value?.ToString() ?? string.Empty;
            }
            catch (Exception ex) when (ex is TargetInvocationException or ArgumentException or NotSupportedException)
            {
                System.Diagnostics.Debug.WriteLine($"展开配置变量 {name} 失败：{ex.Message}");
                return match.Value;
            }
        });
    }
}

/// <summary>
/// fork 自动化通过此事件总线向内置触发器转发运行时事件。
/// 所有 Raise 方法都必须吞掉订阅者异常，避免在异常处理链路中二次抛出异常。
/// </summary>
internal static class ForkAutomationEvents
{
    /// <summary>应用捕获到未处理异常。</summary>
    public static event EventHandler<Exception>? AppException;

    public static void RaiseAppException(Exception exception)
    {
        try
        {
            AppException?.Invoke(null, exception);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"转发应用异常事件失败：{ex.Message}");
        }
    }
}

/// <summary>
/// fork 自动化使用的系统信息读取（电量、运行时间、磁盘剩余空间），跨平台带兜底。
/// </summary>
internal static class ForkSystemInfo
{
    /// <summary>读取电池电量百分比（0~100）与充电状态；无电池或读取失败返回 false。</summary>
    public static bool TryGetBatteryPercent(out int percent, out bool charging)
    {
        percent = 0;
        charging = false;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                if (!GetSystemPowerStatus(out var status)) return false;
                if (status.BatteryFlag == 128 || status.BatteryFlag == 255) return false;
                if (status.BatteryLifePercent == 255) return false;
                percent = status.BatteryLifePercent;
                charging = status.ACLineStatus == 1;
                return true;
            }

            if (OperatingSystem.IsLinux())
            {
                const string root = "/sys/class/power_supply";
                if (!System.IO.Directory.Exists(root)) return false;
                foreach (var dir in System.IO.Directory.EnumerateDirectories(root))
                {
                    var name = System.IO.Path.GetFileName(dir);
                    if (name == null || !name.StartsWith("BAT", StringComparison.OrdinalIgnoreCase)) continue;
                    var capacityPath = System.IO.Path.Combine(dir, "capacity");
                    if (!System.IO.File.Exists(capacityPath)) continue;
                    if (!int.TryParse(System.IO.File.ReadAllText(capacityPath).Trim(), out percent)) continue;
                    var statusPath = System.IO.Path.Combine(dir, "status");
                    var statusText = System.IO.File.Exists(statusPath)
                        ? System.IO.File.ReadAllText(statusPath).Trim()
                        : "";
                    charging = statusText.Equals("Charging", StringComparison.OrdinalIgnoreCase)
                               || statusText.Equals("Full", StringComparison.OrdinalIgnoreCase);
                    return true;
                }

                return false;
            }

            if (OperatingSystem.IsMacOS())
            {
                var psi = new System.Diagnostics.ProcessStartInfo("pmset", "-g batt")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = System.Diagnostics.Process.Start(psi);
                if (proc == null) return false;
                var output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(3000);
                var match = System.Text.RegularExpressions.Regex.Match(output, @"(\d+)%;\s*([^;]+)");
                if (!match.Success) return false;
                percent = int.Parse(match.Groups[1].Value);
                charging = match.Groups[2].Value.Contains("charging", StringComparison.OrdinalIgnoreCase)
                           || match.Groups[2].Value.Contains("charged", StringComparison.OrdinalIgnoreCase);
                return true;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            System.Diagnostics.Debug.WriteLine($"读取电量失败：{ex.Message}");
        }

        return false;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    /// <summary>读取系统内存占用百分比（Windows/Linux；其它平台返回 false）。</summary>
    public static bool TryGetMemoryUsagePercent(out int percent)
    {
        percent = 0;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
                if (GlobalMemoryStatusEx(ref status))
                {
                    percent = (int)status.MemoryLoad;
                    return true;
                }

                return false;
            }

            if (OperatingSystem.IsLinux() && File.Exists("/proc/meminfo"))
            {
                long totalKb = -1;
                long availableKb = -1;
                foreach (var line in File.ReadLines("/proc/meminfo"))
                {
                    if (line.StartsWith("MemTotal:", StringComparison.Ordinal))
                    {
                        totalKb = ParseFirstNumber(line);
                    }
                    else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal))
                    {
                        availableKb = ParseFirstNumber(line);
                    }

                    if (totalKb > 0 && availableKb >= 0)
                    {
                        break;
                    }
                }

                if (totalKb > 0 && availableKb >= 0)
                {
                    percent = (int)Math.Round((totalKb - availableKb) * 100.0 / totalKb);
                    return true;
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            System.Diagnostics.Debug.WriteLine($"读取内存占用失败：{ex.Message}");
        }

        return false;
    }

    private static long ParseFirstNumber(string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 1; i < parts.Length; i++)
        {
            if (long.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }
        }

        return -1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
