using System;
using System.ComponentModel;
using System.Reflection;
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
