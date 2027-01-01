using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using ClassIsland.Core.Attributes;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Models.Automation;
using ClassIsland.Core.Services.Registry;
using ClassIsland.Shared;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services;

/// <summary>
/// fork 插件冲突检测：当插件注册的设置页、行动、触发器与 fork 自定义功能重复时，
/// 从界面注册表里移除插件的重复入口，避免出现两个功能一样的按钮。
/// 只隐藏界面入口，不卸载插件、不阻止插件加载；所有命中都会写日志。
/// </summary>
internal static class PluginConflictService
{
    /// <summary>fork 自定义设置页名称（归一化后比较）。</summary>
    private static readonly string[] ForkPageNames =
    {
        "nlcli 工具箱", "关于 nlcli", "变量调试", "天气详情"
    };

    /// <summary>fork 自定义设置页关键词：插件页名称包含这些关键词时视为同功能重复。</summary>
    private static readonly string[] ForkPageKeywords =
    {
        "nlcli", "问题反馈", "变量调试", "自检", "原生库依赖"
    };

    private static readonly string[] ForkPageIds =
    {
        "nlcli-toolbox", "nlcli-about", "config-debug"
    };

    private static readonly string[] ForkActionNames =
    {
        "创建备份", "还原备份", "写入文件", "等待直到条件满足", "发送 http 请求",
        "复制到剪贴板", "播放提示音或朗读", "发送系统通知", "显示或隐藏主界面", "截屏并保存",
        "打开文件或网址", "文件操作", "下载文件", "结束进程", "自检并自动修复", "锁定屏幕",
        "发送 udp 数据报", "压缩或解压文件", "设置主界面置顶", "系统睡眠或休眠", "清空朗读队列", "读取剪贴板到文件"
    };

    private static readonly string[] ForkActionIds =
    {
        "classisland.fork.createBackup", "classisland.fork.restoreBackup", "classisland.fork.writeFile",
        "classisland.fork.waitUntil", "classisland.fork.httpRequest", "classisland.fork.copyClipboard",
        "classisland.fork.playAudio", "classisland.fork.desktopToast",
        "classisland.fork.mainWindowVisibility", "classisland.fork.screenshot",
        "classisland.fork.openPath", "classisland.fork.fileOperation", "classisland.fork.downloadFile",
        "classisland.fork.killProcess", "classisland.fork.runSelfCheck", "classisland.fork.lockScreen",
        "classisland.fork.sendUdp", "classisland.fork.zip", "classisland.fork.mainWindowTopmost",
        "classisland.fork.systemSleep", "classisland.fork.clearSpeech", "classisland.fork.readClipboard"
    };

    private static readonly string[] ForkTriggerNames =
    {
        "设置变动时", "应用异常时", "网络状态变化时", "文件变化时", "插件变更时",
        "进程启动或退出时", "电量阈值时", "提醒开始或结束时", "前台窗口变化时",
        "电源接通或断开时", "剪贴板变化时", "内存占用阈值时", "磁盘剩余空间不足时", "系统空闲或恢复活动时"
    };

    private static readonly string[] ForkTriggerIds =
    {
        "classisland.fork.settingsChanged", "classisland.fork.appException",
        "classisland.fork.networkStatusChanged", "classisland.fork.fileChanged",
        "classisland.fork.pluginChanged", "classisland.fork.processChanged",
        "classisland.fork.batteryThreshold", "classisland.fork.notificationPlaying"
    };

    private static ILogger? Logger =>
        IAppHost.TryGetService<ILoggerFactory>()?.CreateLogger("PluginConflict");

    public static void ScanAndHide()
    {
        try
        {
            foreach (var (pluginId, context) in PluginService.PluginLoadContexts)
            {
                foreach (var assembly in context.Assemblies)
                {
                    foreach (var type in SafeGetTypes(assembly))
                    {
                        try
                        {
                            foreach (var attribute in type.GetCustomAttributes(false))
                            {
                                switch (attribute)
                                {
                                    case SettingsPageInfo page:
                                        CheckSettingsPage(pluginId, page);
                                        break;
                                    case ActionInfo action:
                                        CheckAction(pluginId, action);
                                        break;
                                    case TriggerInfo trigger:
                                        CheckTrigger(pluginId, trigger);
                                        break;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger?.LogDebug(ex, "[插件冲突] 检查类型 {Type} 失败。", type.FullName);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "[插件冲突] 扫描插件入口失败。");
        }
    }

    private static void CheckSettingsPage(string pluginId, SettingsPageInfo page)
    {
        var name = Normalize(page.Name);
        if (!ForkPageIds.Contains(page.Id, StringComparer.OrdinalIgnoreCase)
            && !ForkPageNames.Any(f => name == Normalize(f))
            && !ForkPageKeywords.Any(k => name.Contains(Normalize(k), StringComparison.Ordinal)))
        {
            return;
        }

        var existing = SettingsWindowRegistryService.Registered
            .FirstOrDefault(x => string.Equals(x.Id, page.Id, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
        {
            return;
        }

        SettingsWindowRegistryService.Registered.Remove(existing);
        Logger?.LogInformation("[插件冲突] 插件 {PluginId} 的设置页「{Name}」与 fork 功能重复，已从导航隐藏。",
            pluginId, page.Name);
    }

    private static void CheckAction(string pluginId, ActionInfo action)
    {
        var name = Normalize(action.Name);
        if (!ForkActionIds.Contains(action.Id, StringComparer.OrdinalIgnoreCase)
            && !ForkActionNames.Any(f => name == Normalize(f)))
        {
            return;
        }

        var removed = IActionService.ActionInfos.Remove(action.Id);
        RemoveActionMenuItems(IActionService.ActionMenuTree, action.Id);
        if (removed)
        {
            Logger?.LogInformation("[插件冲突] 插件 {PluginId} 的行动「{Name}」与 fork 功能重复，已隐藏。",
                pluginId, action.Name);
        }
    }

    private static void RemoveActionMenuItems(ActionMenuTreeNodeCollection nodes, string actionId)
    {
        for (var i = nodes.Count - 1; i >= 0; i--)
        {
            var node = nodes[i];
            if (node is ActionMenuTreeItem item)
            {
                if (string.Equals(item.ActionItemId, actionId, StringComparison.OrdinalIgnoreCase))
                {
                    nodes.RemoveAt(i);
                }
            }
            else if (node is ActionMenuTreeGroup group)
            {
                RemoveActionMenuItems(group.Children, actionId);
            }
        }
    }

    private static void CheckTrigger(string pluginId, TriggerInfo trigger)
    {
        var name = Normalize(trigger.Name);
        if (!ForkTriggerIds.Contains(trigger.Id, StringComparer.OrdinalIgnoreCase)
            && !ForkTriggerNames.Any(f => name == Normalize(f)))
        {
            return;
        }

        var existing = IAutomationService.RegisteredTriggers
            .FirstOrDefault(x => string.Equals(x.Id, trigger.Id, StringComparison.OrdinalIgnoreCase));
        if (existing == null)
        {
            return;
        }

        IAutomationService.RegisteredTriggers.Remove(existing);
        Logger?.LogInformation("[插件冲突] 插件 {PluginId} 的触发器「{Name}」与 fork 功能重复，已隐藏。",
            pluginId, trigger.Name);
    }

    private static string Normalize(string? text) =>
        string.Concat((text ?? string.Empty).Where(c => !char.IsWhiteSpace(c))).ToLowerInvariant();

    private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t != null)!;
        }
        catch
        {
            return Array.Empty<Type>();
        }
    }
}
