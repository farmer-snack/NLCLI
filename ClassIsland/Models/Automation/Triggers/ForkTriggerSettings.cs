using System;
using System.Collections.Generic;

using CommunityToolkit.Mvvm.ComponentModel;

namespace ClassIsland.Models.Automation.Triggers;

/// <summary>「网络状态变化时」触发器的设置。</summary>
public class NetworkStatusChangedTriggerSettings : ObservableRecipient
{
    private int _mode;

    /// <summary>0 = 任意变化；1 = 仅断网；2 = 仅联网。</summary>
    public int Mode
    {
        get => _mode;
        set
        {
            if (value == _mode) return;
            _mode = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「文件变化时」触发器的设置。</summary>
public class FileChangedTriggerSettings : ObservableRecipient
{
    private string _path = "";

    /// <summary>要监视的文件或目录绝对路径（支持环境变量与时间占位符）。</summary>
    public string Path
    {
        get => _path;
        set
        {
            if (value == _path) return;
            _path = value;
            OnPropertyChanged();
        }
    }

    private string _filter = "*.*";

    /// <summary>文件名过滤（通配符），仅在监视目录时生效。</summary>
    public string Filter
    {
        get => _filter;
        set
        {
            if (value == _filter) return;
            _filter = value;
            OnPropertyChanged();
        }
    }

    private int _debounceMilliseconds = 500;

    /// <summary>连续变动合并为一次触发的防抖时长（毫秒）。</summary>
    public int DebounceMilliseconds
    {
        get => _debounceMilliseconds;
        set
        {
            if (value == _debounceMilliseconds) return;
            _debounceMilliseconds = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「插件变更时」触发器的设置。</summary>
public class PluginChangedTriggerSettings : ObservableRecipient
{
    private int _changeKind;

    /// <summary>0 = 任意；1 = 安装/更新；2 = 卸载；3 = 启用；4 = 禁用。</summary>
    public int ChangeKind
    {
        get => _changeKind;
        set
        {
            if (value == _changeKind) return;
            _changeKind = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>一条插件变更记录。</summary>
public sealed class PluginChangeInfo
{
    /// <summary>插件 ID。</summary>
    public string PluginId { get; set; } = "";

    /// <summary>插件显示名。</summary>
    public string PluginName { get; set; } = "";

    /// <summary>1 = 安装/更新；2 = 卸载；3 = 启用；4 = 禁用。</summary>
    public int Kind { get; set; }

    /// <summary>变更描述，用于日志。</summary>
    public string Description { get; set; } = "";

    public static List<PluginChangeInfo> Pending { get; set; } = new();
}

/// <summary>「进程启动或退出时」触发器的设置。</summary>
public class ProcessChangedTriggerSettings : ObservableRecipient
{
    private string _processName = "";

    /// <summary>进程名（可不带 .exe）。</summary>
    public string ProcessName
    {
        get => _processName;
        set
        {
            if (value == _processName) return;
            _processName = value;
            OnPropertyChanged();
        }
    }

    private int _mode;

    /// <summary>0 = 启动或退出；1 = 仅启动；2 = 仅退出。</summary>
    public int Mode
    {
        get => _mode;
        set
        {
            if (value == _mode) return;
            _mode = value;
            OnPropertyChanged();
        }
    }

    private int _pollMilliseconds = 1000;

    public int PollMilliseconds
    {
        get => _pollMilliseconds;
        set
        {
            if (value == _pollMilliseconds) return;
            _pollMilliseconds = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「电量阈值时」触发器的设置。</summary>
public class BatteryThresholdTriggerSettings : ObservableRecipient
{
    private int _threshold = 20;

    /// <summary>电量阈值（0 ~ 100）。</summary>
    public int Threshold
    {
        get => _threshold;
        set
        {
            if (value == _threshold) return;
            _threshold = value;
            OnPropertyChanged();
        }
    }

    private int _mode;

    /// <summary>0 = 低于阈值；1 = 高于阈值。</summary>
    public int Mode
    {
        get => _mode;
        set
        {
            if (value == _mode) return;
            _mode = value;
            OnPropertyChanged();
        }
    }

    private int _checkSeconds = 60;

    public int CheckSeconds
    {
        get => _checkSeconds;
        set
        {
            if (value == _checkSeconds) return;
            _checkSeconds = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「提醒开始或结束时」触发器的设置。</summary>
public class NotificationPlayingTriggerSettings : ObservableRecipient
{
    private int _mode;

    /// <summary>0 = 任意变化；1 = 提醒开始；2 = 提醒结束。</summary>
    public int Mode
    {
        get => _mode;
        set
        {
            if (value == _mode) return;
            _mode = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「前台窗口变化时」触发器的设置。</summary>
public class ForegroundWindowChangedTriggerSettings : ObservableRecipient
{
    private string _processFilter = "";

    /// <summary>只对这些进程生效（逗号分隔，不区分大小写）；留空表示任意进程。</summary>
    public string ProcessFilter
    {
        get => _processFilter;
        set
        {
            if (value == _processFilter) return;
            _processFilter = value;
            OnPropertyChanged();
        }
    }

    private int _pollMilliseconds = 1000;

    public int PollMilliseconds
    {
        get => _pollMilliseconds;
        set
        {
            if (value == _pollMilliseconds) return;
            _pollMilliseconds = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「电源接通或断开时」触发器的设置。</summary>
public class PowerStatusChangedTriggerSettings : ObservableRecipient
{
    private int _mode;

    /// <summary>0 = 任意变化；1 = 接通电源；2 = 断开电源。</summary>
    public int Mode
    {
        get => _mode;
        set
        {
            if (value == _mode) return;
            _mode = value;
            OnPropertyChanged();
        }
    }

    private int _pollSeconds = 5;

    public int PollSeconds
    {
        get => _pollSeconds;
        set
        {
            if (value == _pollSeconds) return;
            _pollSeconds = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「剪贴板变化时」触发器的设置。</summary>
public class ClipboardChangedTriggerSettings : ObservableRecipient
{
    private int _pollMilliseconds = 800;

    public int PollMilliseconds
    {
        get => _pollMilliseconds;
        set
        {
            if (value == _pollMilliseconds) return;
            _pollMilliseconds = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「内存占用阈值时」触发器的设置。</summary>
public class MemoryUsageTriggerSettings : ObservableRecipient
{
    private int _threshold = 85;

    /// <summary>内存占用阈值（百分比）。</summary>
    public int Threshold
    {
        get => _threshold;
        set
        {
            if (value == _threshold) return;
            _threshold = value;
            OnPropertyChanged();
        }
    }

    private int _mode;

    /// <summary>0 = 高于阈值；1 = 低于阈值。</summary>
    public int Mode
    {
        get => _mode;
        set
        {
            if (value == _mode) return;
            _mode = value;
            OnPropertyChanged();
        }
    }

    private int _checkSeconds = 10;

    public int CheckSeconds
    {
        get => _checkSeconds;
        set
        {
            if (value == _checkSeconds) return;
            _checkSeconds = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「磁盘剩余空间不足时」触发器的设置。</summary>
public class DiskSpaceLowTriggerSettings : ObservableRecipient
{
    private double _thresholdGb = 5;

    /// <summary>剩余空间阈值（GB），剩余空间低于该值时触发一次。</summary>
    public double ThresholdGb
    {
        get => _thresholdGb;
        set
        {
            if (Math.Abs(value - _thresholdGb) < 0.001) return;
            _thresholdGb = value;
            OnPropertyChanged();
        }
    }

    private int _checkSeconds = 60;

    public int CheckSeconds
    {
        get => _checkSeconds;
        set
        {
            if (value == _checkSeconds) return;
            _checkSeconds = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「系统空闲或恢复活动时」触发器的设置。</summary>
public class IdleTriggerSettings : ObservableRecipient
{
    private int _idleSeconds = 300;

    /// <summary>无输入达到多少秒视为空闲。</summary>
    public int IdleSeconds
    {
        get => _idleSeconds;
        set
        {
            if (value == _idleSeconds) return;
            _idleSeconds = value;
            OnPropertyChanged();
        }
    }

    private int _mode;

    /// <summary>0 = 进入空闲；1 = 恢复活动（仅从空闲状态恢复时触发）。</summary>
    public int Mode
    {
        get => _mode;
        set
        {
            if (value == _mode) return;
            _mode = value;
            OnPropertyChanged();
        }
    }

    private int _pollSeconds = 5;

    public int PollSeconds
    {
        get => _pollSeconds;
        set
        {
            if (value == _pollSeconds) return;
            _pollSeconds = value;
            OnPropertyChanged();
        }
    }
}
