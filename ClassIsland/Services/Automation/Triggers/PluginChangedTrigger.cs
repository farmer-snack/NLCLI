using System;
using System.Collections.Generic;
using System.Linq;

using Avalonia.Threading;

using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Shared;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.Automation.Triggers;

/// <summary>
/// 「插件变更时」触发器：插件安装/卸载/启用/禁用后触发。
/// 本次启动检测到的变化在触发器加载时会补触发一次；运行期变化即时触发。
/// </summary>
[TriggerInfo("classisland.fork.pluginChanged", "插件变更时", "\ue071")]
public class PluginChangedTrigger : TriggerBase<PluginChangedTriggerSettings>
{
    private static readonly HashSet<string> ConsumedPendingWorkflows = new(StringComparer.OrdinalIgnoreCase);

    private bool _isLoaded;
    private bool _consumedPending;

    private ILogger<PluginChangedTrigger>? Logger => IAppHost.TryGetService<ILogger<PluginChangedTrigger>>();

    public override void Loaded()
    {
        UnLoaded();
        _isLoaded = true;
        _consumedPending = false;
        PluginChangeMonitor.Changed += OnChanged;

        // 启动阶段检测到的变更在触发器加载时补触发一次（仅当存在匹配项）。
        var pending = PluginChangeMonitor.PendingChanges;
        var workflowKey = AssociatedWorkflow?.ActionSet?.Guid.ToString();
        var shouldConsume = workflowKey == null || MarkPendingConsumed(workflowKey);
        if (pending.Any(Matches) && shouldConsume)
        {
            _consumedPending = true;
            var description = string.Join("；", pending.Where(Matches).Select(x => $"{x.PluginName}：{x.Description}"));
            Logger?.LogInformation("[自动化·插件变更] 检测到启动期间插件变化：{Description}", description);
            Dispatcher.UIThread.Post(() =>
            {
                if (_isLoaded && _consumedPending)
                {
                    Trigger();
                }
            });
        }
    }

    public override void UnLoaded()
    {
        _isLoaded = false;
        PluginChangeMonitor.Changed -= OnChanged;
    }

    private void OnChanged(object? sender, PluginChangeInfo change)
    {
        if (!_isLoaded || !Matches(change))
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (_isLoaded)
            {
                Trigger();
            }
        });
    }

    private static bool MarkPendingConsumed(string workflowKey)
    {
        lock (ConsumedPendingWorkflows)
        {
            return ConsumedPendingWorkflows.Add(workflowKey);
        }
    }

    private bool Matches(PluginChangeInfo change)
    {
        return Settings.ChangeKind == 0 || Settings.ChangeKind == change.Kind;
    }
}
