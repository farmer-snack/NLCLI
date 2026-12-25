using CommunityToolkit.Mvvm.ComponentModel;

namespace ClassIsland.Models.Actions;

/// <summary>
/// 「还原备份」行动的设置。复用官方 Backups/ 目录中的备份包。
/// </summary>
public class RestoreBackupActionSettings : ObservableRecipient
{
    private int _selectionMode = 0;

    /// <summary>0 = 最近一次备份；1 = 按名称指定备份。</summary>
    public int SelectionMode
    {
        get => _selectionMode;
        set
        {
            if (value == _selectionMode) return;
                _selectionMode = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsBackupNameVisible));
            }
        }

    public bool IsBackupNameVisible => _selectionMode == 1;

    private string _backupName = "";

    /// <summary>按名称指定时的备份文件名（含 .zip）。</summary>
    public string BackupName
    {
        get => _backupName;
        set
        {
            if (value == _backupName) return;
            _backupName = value;
            OnPropertyChanged();
        }
    }

    private bool _cleanBeforeRestore = true;

    /// <summary>还原前是否先清空现有配置（对应官方「完全恢复」模式）。</summary>
    public bool CleanBeforeRestore
    {
        get => _cleanBeforeRestore;
        set
        {
            if (value == _cleanBeforeRestore) return;
            _cleanBeforeRestore = value;
            OnPropertyChanged();
        }
    }

    private bool _restartAfterRestore = true;

    /// <summary>还原后是否自动重启应用以加载配置。</summary>
    public bool RestartAfterRestore
    {
        get => _restartAfterRestore;
        set
        {
            if (value == _restartAfterRestore) return;
            _restartAfterRestore = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>
/// 「创建备份」行动的设置。直接调用官方 FileFolderService.CreateBackupAsync。
/// </summary>
public class CreateBackupActionSettings : ObservableRecipient
{
    private bool _isAutoBackup = false;

    /// <summary>是否标记为自动备份（文件名加 Auto_ 前缀，受自动备份数量上限管理）。</summary>
    public bool IsAutoBackup
    {
        get => _isAutoBackup;
        set
        {
            if (value == _isAutoBackup) return;
            _isAutoBackup = value;
            OnPropertyChanged();
        }
    }

    private string _fileNamePrefix = "";

    /// <summary>可选的自定义文件名前缀，留空则使用官方默认时间戳命名。</summary>
    public string FileNamePrefix
    {
        get => _fileNamePrefix;
        set
        {
            if (value == _fileNamePrefix) return;
            _fileNamePrefix = value;
            OnPropertyChanged();
        }
    }
}
