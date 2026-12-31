using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Automation.Triggers;

namespace ClassIsland.Controls.TriggerSettingsControls;

/// <summary>「网络状态变化时」设置控件。</summary>
public class NetworkStatusChangedTriggerSettingsControl : TriggerSettingsControlBase<NetworkStatusChangedTriggerSettings>
{
    public NetworkStatusChangedTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("触发时机", ForkSettingsControlFactory.Combo("Settings.Mode", "任意变化", "仅断网", "仅联网")),
            ForkSettingsControlFactory.Help("依赖系统网络可用性事件，网络接口切换时可能有一次短暂抖动。"));
    }
}

/// <summary>「文件变化时」设置控件。</summary>
public class FileChangedTriggerSettingsControl : TriggerSettingsControlBase<FileChangedTriggerSettings>
{
    public FileChangedTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("监视路径（文件或目录）", ForkSettingsControlFactory.TextBox("Settings.Path", "例如 C:\\ClassIsland\\data.txt 或 C:\\ClassIsland\\data")),
            ForkSettingsControlFactory.Row("文件名过滤（监视目录时生效）", ForkSettingsControlFactory.TextBox("Settings.Filter", "例如 *.txt")),
            ForkSettingsControlFactory.Row("防抖（毫秒）", ForkSettingsControlFactory.Number("Settings.DebounceMilliseconds", 0, 60000, 100)),
            ForkSettingsControlFactory.Help("监视指定文件或目录的修改、新增、删除、重命名。连续变动会合并为一次触发。路径支持占位符。"));
    }
}

/// <summary>「插件变更时」设置控件。</summary>
public class PluginChangedTriggerSettingsControl : TriggerSettingsControlBase<PluginChangedTriggerSettings>
{
    public PluginChangedTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("变更类型", ForkSettingsControlFactory.Combo("Settings.ChangeKind", "任意变化", "安装或更新", "卸载", "启用", "禁用")),
            ForkSettingsControlFactory.Help("启动时会对比上次启动的插件快照，检测到变化后补触发一次；运行期安装/卸载插件即时触发。"));
    }
}
