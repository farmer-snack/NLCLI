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
