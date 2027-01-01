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

/// <summary>「进程启动或退出时」设置控件。</summary>
public class ProcessChangedTriggerSettingsControl : TriggerSettingsControlBase<ProcessChangedTriggerSettings>
{
    public ProcessChangedTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("进程名（可不带 .exe）", ForkSettingsControlFactory.TextBox("Settings.ProcessName", "例如 WeChat")),
            ForkSettingsControlFactory.Row("触发时机", ForkSettingsControlFactory.Combo("Settings.Mode", "启动或退出", "仅启动", "仅退出")),
            ForkSettingsControlFactory.Row("轮询间隔（毫秒）", ForkSettingsControlFactory.Number("Settings.PollMilliseconds", 200, 60000, 200)),
            ForkSettingsControlFactory.Help("通过轮询进程列表检测变化；进程出现/消失时触发工作流。"));
    }
}

/// <summary>「电量阈值时」设置控件。</summary>
public class BatteryThresholdTriggerSettingsControl : TriggerSettingsControlBase<BatteryThresholdTriggerSettings>
{
    public BatteryThresholdTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("阈值（%）", ForkSettingsControlFactory.Number("Settings.Threshold", 0, 100)),
            ForkSettingsControlFactory.Row("触发时机", ForkSettingsControlFactory.Combo("Settings.Mode", "低于阈值", "高于阈值")),
            ForkSettingsControlFactory.Row("检查间隔（秒）", ForkSettingsControlFactory.Number("Settings.CheckSeconds", 5, 3600, 5)),
            ForkSettingsControlFactory.Help("电量从阈值另一侧跨到设定侧时触发一次；无电池设备不会触发。"));
    }
}

/// <summary>「提醒开始或结束时」设置控件。</summary>
public class NotificationPlayingTriggerSettingsControl : TriggerSettingsControlBase<NotificationPlayingTriggerSettings>
{
    public NotificationPlayingTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("触发时机", ForkSettingsControlFactory.Combo("Settings.Mode", "任意变化", "提醒开始", "提醒结束")),
            ForkSettingsControlFactory.Help("监听提醒宿主的播放状态，开始/结束播放提醒时触发。"));
    }
}

/// <summary>「前台窗口变化时」设置控件。</summary>
public class ForegroundWindowChangedTriggerSettingsControl : TriggerSettingsControlBase<ForegroundWindowChangedTriggerSettings>
{
    public ForegroundWindowChangedTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("只对这些进程生效（逗号分隔，留空=任意）", ForkSettingsControlFactory.TextBox("Settings.ProcessFilter", "例如 chrome,Code")),
            ForkSettingsControlFactory.Row("轮询间隔（毫秒）", ForkSettingsControlFactory.Number("Settings.PollMilliseconds", 200, 60000, 200)),
            ForkSettingsControlFactory.Help("当前前台窗口的进程或标题变化时触发；目前仅 Windows 支持。"));
    }
}

/// <summary>「电源接通或断开时」设置控件。</summary>
public class PowerStatusChangedTriggerSettingsControl : TriggerSettingsControlBase<PowerStatusChangedTriggerSettings>
{
    public PowerStatusChangedTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("触发时机", ForkSettingsControlFactory.Combo("Settings.Mode", "任意变化", "接通电源", "断开电源")),
            ForkSettingsControlFactory.Row("检查间隔（秒）", ForkSettingsControlFactory.Number("Settings.PollSeconds", 1, 600, 1)),
            ForkSettingsControlFactory.Help("通过电池/电源状态轮询判断，无电池的台式机不会触发。"));
    }
}

/// <summary>「剪贴板变化时」设置控件。</summary>
public class ClipboardChangedTriggerSettingsControl : TriggerSettingsControlBase<ClipboardChangedTriggerSettings>
{
    public ClipboardChangedTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("轮询间隔（毫秒）", ForkSettingsControlFactory.Number("Settings.PollMilliseconds", 300, 60000, 100)),
            ForkSettingsControlFactory.Help("在 UI 线程读取剪贴板文本，内容变化时触发；最小间隔 300 毫秒。"));
    }
}

/// <summary>「内存占用阈值时」设置控件。</summary>
public class MemoryUsageTriggerSettingsControl : TriggerSettingsControlBase<MemoryUsageTriggerSettings>
{
    public MemoryUsageTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("阈值（%）", ForkSettingsControlFactory.Number("Settings.Threshold", 0, 100)),
            ForkSettingsControlFactory.Row("触发时机", ForkSettingsControlFactory.Combo("Settings.Mode", "高于阈值", "低于阈值")),
            ForkSettingsControlFactory.Row("检查间隔（秒）", ForkSettingsControlFactory.Number("Settings.CheckSeconds", 2, 3600, 2)),
            ForkSettingsControlFactory.Help("内存占用从另一侧跨入阈值时触发一次；仅 Windows 与 Linux 可读取。"));
    }
}

/// <summary>「磁盘剩余空间不足时」设置控件。</summary>
public class DiskSpaceLowTriggerSettingsControl : TriggerSettingsControlBase<DiskSpaceLowTriggerSettings>
{
    public DiskSpaceLowTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("剩余空间低于（GB）", ForkSettingsControlFactory.Number("Settings.ThresholdGb", 0, 100000, 0.5m)),
            ForkSettingsControlFactory.Row("检查间隔（秒）", ForkSettingsControlFactory.Number("Settings.CheckSeconds", 10, 3600, 10)),
            ForkSettingsControlFactory.Help("监控应用所在磁盘，剩余空间跌破阈值时触发一次。"));
    }
}

/// <summary>「系统空闲或恢复活动时」设置控件。</summary>
public class IdleTriggerSettingsControl : TriggerSettingsControlBase<IdleTriggerSettings>
{
    public IdleTriggerSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("空闲时长（秒）", ForkSettingsControlFactory.Number("Settings.IdleSeconds", 10, 86400, 10)),
            ForkSettingsControlFactory.Row("触发时机", ForkSettingsControlFactory.Combo("Settings.Mode", "进入空闲", "恢复活动")),
            ForkSettingsControlFactory.Row("检查间隔（秒）", ForkSettingsControlFactory.Number("Settings.PollSeconds", 1, 600, 1)),
            ForkSettingsControlFactory.Help("当前仅 Windows 支持；按无键鼠输入时长判断是否空闲。"));
    }
}
