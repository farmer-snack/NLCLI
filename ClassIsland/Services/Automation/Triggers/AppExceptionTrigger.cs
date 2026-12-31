using System;

using Avalonia.Threading;

using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;

namespace ClassIsland.Services.Automation.Triggers;

/// <summary>
/// 「应用异常时」触发器：应用捕获到未处理异常时触发。
/// 典型用法：异常时自动备份配置、写日志、发通知，或配合「还原备份」兜底。
/// 事件在异常处理链路里触发，所有订阅异常都会被吞掉，不会影响原有的崩溃处理流程。
/// </summary>
[TriggerInfo("classisland.fork.appException", "应用异常时", "\ue7ba")]
public class AppExceptionTrigger : TriggerBase
{
    public override void Loaded()
    {
        UnLoaded();
        ForkAutomationEvents.AppException += OnAppException;
    }

    public override void UnLoaded()
    {
        ForkAutomationEvents.AppException -= OnAppException;
    }

    private void OnAppException(object? sender, Exception exception)
    {
        // 异常可能来自任意线程，统一投递到 UI 线程执行工作流。
        Dispatcher.UIThread.Post(() => Trigger());
    }
}
