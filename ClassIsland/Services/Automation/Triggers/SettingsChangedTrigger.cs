using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Threading;

using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Shared;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.Automation.Triggers;

/// <summary>
/// 「设置变动时」触发器：应用设置（Settings.json 中的变量）发生变动时触发。
/// 连续变动经防抖合并为一次触发；启动初期有一段宽限期避开初始化赋值刷屏。
/// 与「创建备份」行动组合，可在配置变动后自动留底。
/// 若关联工作流的行动里包含「还原备份」，默认跳过触发：还原备份会写配置并重启，
/// 会再次引发设置变动，形成「还原 → 变动 → 再还原」死循环。
/// </summary>
[TriggerInfo("classisland.fork.settingsChanged", "设置变动时", "\ue74f")]
public class SettingsChangedTrigger : TriggerBase<SettingsChangedTriggerSettings>
{
    /// <summary>「还原备份」行动的注册 ID。</summary>
    private const string RestoreBackupActionId = "classisland.fork.restoreBackup";

    private DateTime _loadedAt = DateTime.UtcNow;    private CancellationTokenSource? _debounceCts;
    private readonly object _gate = new();
    private bool _subscribedToSettingsObject;
    private bool _skippedRestoreLoopLogged;

    private SettingsService SettingsService => App.GetService<SettingsService>();

    private ILogger<SettingsChangedTrigger>? Logger => IAppHost.TryGetService<ILogger<SettingsChangedTrigger>>();

    /// <summary>
    /// 关联工作流的行动中是否包含「还原备份」——命中则默认跳过触发，防止死循环。
    /// </summary>
    private bool WorkflowContainsRestoreBackup()
    {
        var actions = AssociatedWorkflow?.ActionSet?.ActionItems;
        if (actions == null)
        {
            return false;
        }
        foreach (var item in actions)
        {
            if (string.Equals(item.Id, RestoreBackupActionId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public override void Loaded()
    {
        // 触发器可能因切换配置方案/重载自动化被重复 Loaded，先退订避免重复订阅。
        UnLoaded();
        _loadedAt = DateTime.UtcNow;
        SettingsService.PropertyChanged -= SettingsServiceOnPropertyChanged;
        SettingsService.PropertyChanged += SettingsServiceOnPropertyChanged;
        SubscribeSettingsObject();
    }

    public override void UnLoaded()
    {
        SettingsService.PropertyChanged -= SettingsServiceOnPropertyChanged;
        UnsubscribeSettingsObject();
        CancelDebounce();
    }

    private void SubscribeSettingsObject()
    {
        if (_subscribedToSettingsObject)
        {
            return;
        }
        SettingsService.Settings.PropertyChanged -= SettingsOnPropertyChanged;
        SettingsService.Settings.PropertyChanged += SettingsOnPropertyChanged;
        _subscribedToSettingsObject = true;
    }

    private void UnsubscribeSettingsObject()
    {
        if (!_subscribedToSettingsObject)
        {
            return;
        }
        SettingsService.Settings.PropertyChanged -= SettingsOnPropertyChanged;
        _subscribedToSettingsObject = false;
    }

    private void SettingsServiceOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Settings 对象可能被整体替换（LoadSettingsAsync），需要重新挂接订阅。
        if (e.PropertyName == nameof(SettingsService.Settings))
        {
            UnsubscribeSettingsObject();
            SubscribeSettingsObject();
            ScheduleTrigger();
        }
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        ScheduleTrigger();
    }

    private void ScheduleTrigger()
    {
        // 启动宽限期内忽略初始化赋值，避免刚启动就触发一堆行动。
        var grace = Math.Max(0, Settings.StartupGraceSeconds);
        if (DateTime.UtcNow - _loadedAt < TimeSpan.FromSeconds(grace))
        {
            return;
        }

        var debounce = Math.Max(0, Settings.DebounceMilliseconds);
        lock (_gate)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            var cts = new CancellationTokenSource();
            _debounceCts = cts;
            Dispatcher.UIThread.Post(async () =>
            {
                try
                {
                    if (debounce > 0)
                    {
                        await Task.Delay(debounce, cts.Token);
                    }
                    if (!cts.IsCancellationRequested)
                    {
                        // 默认跳过：工作流包含「还原备份」行动时，触发还原会改配置并重启，
                        // 又会引发设置变动而再次触发，形成死循环。
                        if (Settings.SkipRestoreBackupLoop && WorkflowContainsRestoreBackup())
                        {
                            if (!_skippedRestoreLoopLogged)
                            {
                                _skippedRestoreLoopLogged = true;
                                Logger?.LogWarning(
                                    "[自动化·设置变动时] 关联工作流包含「还原备份」行动，已默认跳过触发以避免「还原→设置变动→再还原」死循环。");
                            }
                            return;
                        }
                        Trigger();
                    }
                }
                catch (OperationCanceledException)
                {
                    // 新的变动重排了防抖，本次取消属正常。
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"设置变动触发器防抖失败：{ex.Message}");
                }
            });
        }
    }

    private void CancelDebounce()
    {
        lock (_gate)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = null;
        }
    }
}
