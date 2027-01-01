using System;
using System.ComponentModel;
using System.IO;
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
/// 「文件变化时」触发器：监视指定文件或目录，内容修改/新增/删除时触发。
/// 连续变动经防抖合并为一次；监视路径变化后自动重建监视器。
/// </summary>
[TriggerInfo("classisland.fork.fileChanged", "文件变化时", "\ue8a5")]
public class FileChangedTrigger : TriggerBase<FileChangedTriggerSettings>
{
    private FileSystemWatcher? _watcher;
    private CancellationTokenSource? _debounceCts;
    private readonly object _gate = new();
    private bool _isLoaded;

    private ILogger<FileChangedTrigger>? Logger => IAppHost.TryGetService<ILogger<FileChangedTrigger>>();

    public override void Loaded()
    {
        UnLoaded();
        _isLoaded = true;
        Settings.PropertyChanged -= SettingsOnPropertyChanged;
        Settings.PropertyChanged += SettingsOnPropertyChanged;
        RebuildWatcher();
    }

    public override void UnLoaded()
    {
        _isLoaded = false;
        Settings.PropertyChanged -= SettingsOnPropertyChanged;
        DisposeWatcher();
        CancelDebounce();
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(FileChangedTriggerSettings.Path)
            or nameof(FileChangedTriggerSettings.Filter)
            or null)
        {
            RebuildWatcher();
        }
    }

    private void RebuildWatcher()
    {
        DisposeWatcher();

        var path = ForkTextTemplateHelper.Expand(Settings.Path).Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            path = Environment.ExpandEnvironmentVariables(path);
            string directory;
            string filter;
            if (Directory.Exists(path))
            {
                directory = path;
                filter = string.IsNullOrWhiteSpace(Settings.Filter) ? "*.*" : Settings.Filter.Trim();
            }
            else
            {
                directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? "";
                filter = Path.GetFileName(path);
                if (string.IsNullOrWhiteSpace(filter))
                {
                    filter = "*.*";
                }
            }

            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                Logger?.LogWarning("[自动化·文件变化] 监视目录不存在：{Directory}", directory);
                return;
            }

            var watcher = new FileSystemWatcher(directory, filter)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName |
                               NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
                IncludeSubdirectories = false,
                EnableRaisingEvents = false
            };
            watcher.Changed += OnWatcherChanged;
            watcher.Created += OnWatcherChanged;
            watcher.Deleted += OnWatcherChanged;
            watcher.Renamed += OnWatcherRenamed;
            watcher.Error += OnWatcherError;
            watcher.EnableRaisingEvents = true;
            _watcher = watcher;
        }
        catch (Exception ex)
        {
            Logger?.LogWarning(ex, "[自动化·文件变化] 创建监视器失败：{Path}", path);
        }
    }

    private void DisposeWatcher()
    {
        var watcher = Interlocked.Exchange(ref _watcher, null);
        if (watcher == null)
        {
            return;
        }

        try
        {
            watcher.EnableRaisingEvents = false;
            watcher.Changed -= OnWatcherChanged;
            watcher.Created -= OnWatcherChanged;
            watcher.Deleted -= OnWatcherChanged;
            watcher.Renamed -= OnWatcherRenamed;
            watcher.Error -= OnWatcherError;
            watcher.Dispose();
        }
        catch (Exception ex)
        {
            Logger?.LogDebug(ex, "[自动化·文件变化] 释放监视器失败。");
        }
    }

    private void OnWatcherChanged(object sender, FileSystemEventArgs e)
    {
        if (_isLoaded)
        {
            ScheduleTrigger();
        }
    }

    private void OnWatcherRenamed(object sender, RenamedEventArgs e)
    {
        if (_isLoaded)
        {
            ScheduleTrigger();
        }
    }

    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        Logger?.LogWarning(e.GetException(), "[自动化·文件变化] 监视器出错，正在重建。");
        Dispatcher.UIThread.Post(() =>
        {
            if (_isLoaded)
            {
                RebuildWatcher();
            }
        });
    }

    private void ScheduleTrigger()
    {
        var delay = Math.Clamp(Settings.DebounceMilliseconds, 0, 60000);
        var cts = new CancellationTokenSource();
        lock (_gate)
        {
            // 必须在锁内替换，避免文件系统回调并发调用时丢失 CTS / 竞态触发。
            var previous = _debounceCts;
            _debounceCts = cts;
            previous?.Cancel();
        }

        _ = Task.Delay(delay, cts.Token).ContinueWith(t =>
        {
            if (t.IsCanceled || !_isLoaded)
            {
                cts.Dispose();
                return;
            }

            Dispatcher.UIThread.Post(() =>
            {
                if (_isLoaded && !cts.IsCancellationRequested)
                {
                    Trigger();
                }
                cts.Dispose();
            });
        }, TaskScheduler.Default);
    }

    private void CancelDebounce()
    {
        CancellationTokenSource? cts;
        lock (_gate)
        {
            cts = _debounceCts;
            _debounceCts = null;
        }

        cts?.Cancel();
    }
}
