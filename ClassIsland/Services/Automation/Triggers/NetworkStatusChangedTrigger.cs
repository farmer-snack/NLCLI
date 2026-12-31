using System;
using System.Net.NetworkInformation;

using Avalonia.Threading;

using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;
using ClassIsland.Models.Automation.Triggers;

namespace ClassIsland.Services.Automation.Triggers;

/// <summary>
/// 「网络状态变化时」触发器：联网/断网切换时触发。
/// 可只响应断网或只响应联网，配合天气提醒、HTTP 行动使用。
/// </summary>
[TriggerInfo("classisland.fork.networkStatusChanged", "网络状态变化时", "\ue774")]
public class NetworkStatusChangedTrigger : TriggerBase<NetworkStatusChangedTriggerSettings>
{
    private bool _isLoaded;

    public override void Loaded()
    {
        UnLoaded();
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
        _isLoaded = true;
    }

    public override void UnLoaded()
    {
        _isLoaded = false;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (!_isLoaded)
        {
            return;
        }

        // 0 = 任意变化；1 = 仅断网；2 = 仅联网。
        if (Settings.Mode == 1 && e.IsAvailable)
        {
            return;
        }

        if (Settings.Mode == 2 && !e.IsAvailable)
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
}
