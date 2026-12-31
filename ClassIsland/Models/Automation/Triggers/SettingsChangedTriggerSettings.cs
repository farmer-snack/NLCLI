using CommunityToolkit.Mvvm.ComponentModel;

namespace ClassIsland.Models.Automation.Triggers;

/// <summary>「设置变动时」触发器的设置。</summary>
public class SettingsChangedTriggerSettings : ObservableRecipient
{
    private int _debounceMilliseconds = 1000;

    /// <summary>连续设置变动合并为一次触发的防抖时长（毫秒）。</summary>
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

    private int _startupGraceSeconds = 5;

    /// <summary>应用启动后多少秒内忽略设置变动（避开初始化赋值刷屏）。</summary>
    public int StartupGraceSeconds
    {
        get => _startupGraceSeconds;
        set
        {
            if (value == _startupGraceSeconds) return;
            _startupGraceSeconds = value;
            OnPropertyChanged();
        }
    }

    private bool _skipRestoreBackupLoop = true;

    /// <summary>
    /// 关联工作流包含「还原备份」行动时是否跳过触发（默认开启）。
    /// 还原备份会改写配置并重启，若不跳过会形成「还原→设置变动→再还原」死循环。
    /// </summary>
    public bool SkipRestoreBackupLoop
    {
        get => _skipRestoreBackupLoop;
        set
        {
            if (value == _skipRestoreBackupLoop) return;
            _skipRestoreBackupLoop = value;
            OnPropertyChanged();
        }
    }
}
