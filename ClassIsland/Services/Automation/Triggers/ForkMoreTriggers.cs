using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Threading;

using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Shared;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.Automation.Triggers;

/// <summary>
/// 「电源接通或断开时」触发器：插电/拔电状态变化时触发。
/// 无电池设备（始终接电）不会触发。
/// </summary>
[TriggerInfo("classisland.fork.powerStatusChanged", "电源接通或断开时", "\ue83f")]
public class PowerStatusChangedTrigger : TriggerBase<PowerStatusChangedTriggerSettings>
{
    private CancellationTokenSource? _cts;
    private volatile bool _wasCharging;

    private ILogger<PowerStatusChangedTrigger>? Logger => IAppHost.TryGetService<ILogger<PowerStatusChangedTrigger>>();

    public override void Loaded()
    {
        UnLoaded();
        if (!ForkSystemInfo.TryGetBatteryPercent(out _, out var charging))
        {
            Logger?.LogInformation("[自动化·电源状态] 未检测到电池，触发器不会触发。");
            return;
        }

        _wasCharging = charging;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(() => PollLoopAsync(token), token);
    }

    public override void UnLoaded()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts != null)
        {
            try { cts.Cancel(); } catch { /* 忽略释放竞态 */ }
            cts.Dispose();
        }
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(Settings.PollSeconds, 1, 600)), token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (!ForkSystemInfo.TryGetBatteryPercent(out _, out var charging))
            {
                continue;
            }

            if (charging == _wasCharging)
            {
                continue;
            }

            _wasCharging = charging;
            // 0 = 任意；1 = 接通电源；2 = 断开电源。
            if ((Settings.Mode == 1 && !charging) || (Settings.Mode == 2 && charging))
            {
                continue;
            }

            Dispatcher.UIThread.Post(() =>
            {
                if (!token.IsCancellationRequested)
                {
                    Trigger();
                }
            });
        }
    }
}

/// <summary>
/// 「剪贴板变化时」触发器：轮询剪贴板文本，内容变化时触发。
/// 需要在 UI 线程读取剪贴板，按间隔轮询（最小 300 毫秒）。
/// </summary>
[TriggerInfo("classisland.fork.clipboardChanged", "剪贴板变化时", "\ue8c8")]
public class ClipboardChangedTrigger : TriggerBase<ClipboardChangedTriggerSettings>
{
    private DispatcherTimer? _timer;
    private string? _lastText;
    private bool _hasBaseline;
    private bool _isReading;
    private bool _isLoaded;

    public override void Loaded()
    {
        UnLoaded();
        _isLoaded = true;
        _hasBaseline = false;
        _lastText = null;
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(Math.Clamp(Settings.PollMilliseconds, 300, 60000))
        };
        _timer.Tick += OnTick;
        _timer.Start();
        Settings.PropertyChanged += OnSettingsChanged;
    }

    public override void UnLoaded()
    {
        _isLoaded = false;
        Settings.PropertyChanged -= OnSettingsChanged;
        if (_timer != null)
        {
            _timer.Tick -= OnTick;
            _timer.Stop();
            _timer = null;
        }
    }

    private void OnSettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ClipboardChangedTriggerSettings.PollMilliseconds) && _timer != null)
        {
            _timer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(Settings.PollMilliseconds, 300, 60000));
        }
    }

    private async void OnTick(object? sender, EventArgs e)
    {
        if (!_isLoaded || _isReading)
        {
            return;
        }

        _isReading = true;
        try
        {
            var window = AppBase.Current.MainWindow;
            var clipboard = window != null ? TopLevel.GetTopLevel(window)?.Clipboard : null;
            if (clipboard == null)
            {
                return;
            }

            var text = await clipboard.TryGetTextAsync() ?? "";
            if (!_hasBaseline)
            {
                _hasBaseline = true;
                _lastText = text;
                return;
            }

            if (string.Equals(text, _lastText, StringComparison.Ordinal))
            {
                return;
            }

            _lastText = text;
            if (_isLoaded)
            {
                Trigger();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"读取剪贴板失败：{ex.Message}");
        }
        finally
        {
            _isReading = false;
        }
    }
}

/// <summary>
/// 「内存占用阈值时」触发器：内存占用高于/低于指定百分比且跨过阈值时触发。
/// 仅 Windows 与 Linux 可读取系统内存占用。
/// </summary>
[TriggerInfo("classisland.fork.memoryUsage", "内存占用阈值时", "\ue950")]
public class MemoryUsageTrigger : TriggerBase<MemoryUsageTriggerSettings>
{
    private CancellationTokenSource? _cts;
    private volatile bool _lastCondition;

    public override void Loaded()
    {
        UnLoaded();
        _lastCondition = ForkSystemInfo.TryGetMemoryUsagePercent(out var percent) && IsConditionMet(percent);
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(() => PollLoopAsync(token), token);
    }

    public override void UnLoaded()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts != null)
        {
            try { cts.Cancel(); } catch { /* 忽略释放竞态 */ }
            cts.Dispose();
        }
    }

    private bool IsConditionMet(int percent)
    {
        var threshold = Math.Clamp(Settings.Threshold, 0, 100);
        // 0 = 高于阈值；1 = 低于阈值。
        return Settings.Mode == 1 ? percent < threshold : percent > threshold;
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(Settings.CheckSeconds, 2, 3600)), token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (!ForkSystemInfo.TryGetMemoryUsagePercent(out var percent))
            {
                continue;
            }

            var condition = IsConditionMet(percent);
            var shouldTrigger = condition && !_lastCondition;
            _lastCondition = condition;
            if (shouldTrigger)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (!token.IsCancellationRequested)
                    {
                        Trigger();
                    }
                });
            }
        }
    }
}

/// <summary>
/// 「磁盘剩余空间不足时」触发器：应用所在磁盘的剩余空间低于阈值时触发一次。
/// </summary>
[TriggerInfo("classisland.fork.diskSpaceLow", "磁盘剩余空间不足时", "\ue8a9")]
public class DiskSpaceLowTrigger : TriggerBase<DiskSpaceLowTriggerSettings>
{
    private CancellationTokenSource? _cts;
    private volatile bool _lastCondition;

    public override void Loaded()
    {
        UnLoaded();
        _lastCondition = TryGetFreeGb(out var freeGb) && IsConditionMet(freeGb);
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(() => PollLoopAsync(token), token);
    }

    public override void UnLoaded()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts != null)
        {
            try { cts.Cancel(); } catch { /* 忽略释放竞态 */ }
            cts.Dispose();
        }
    }

    private bool IsConditionMet(double freeGb) => freeGb < Math.Max(0, Settings.ThresholdGb);

    private static bool TryGetFreeGb(out double freeGb)
    {
        freeGb = 0;
        try
        {
            var root = Path.GetPathRoot(AppContext.BaseDirectory);
            if (string.IsNullOrWhiteSpace(root))
            {
                return false;
            }

            var drive = new DriveInfo(root);
            if (!drive.IsReady)
            {
                return false;
            }

            freeGb = drive.AvailableFreeSpace / 1024d / 1024d / 1024d;
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(Settings.CheckSeconds, 10, 3600)), token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (!TryGetFreeGb(out var freeGb))
            {
                continue;
            }

            var condition = IsConditionMet(freeGb);
            var shouldTrigger = condition && !_lastCondition;
            _lastCondition = condition;
            if (shouldTrigger)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (!token.IsCancellationRequested)
                    {
                        Trigger();
                    }
                });
            }
        }
    }
}

/// <summary>
/// 「系统空闲或恢复活动时」触发器（当前仅 Windows）：无键鼠输入达到设定时长视为空闲。
/// </summary>
[TriggerInfo("classisland.fork.idle", "系统空闲或恢复活动时", "\ue823")]
public class IdleTrigger : TriggerBase<IdleTriggerSettings>
{
    private CancellationTokenSource? _cts;
    private volatile bool _wasIdle;

    private ILogger<IdleTrigger>? Logger => IAppHost.TryGetService<ILogger<IdleTrigger>>();

    public override void Loaded()
    {
        UnLoaded();
        if (!OperatingSystem.IsWindows())
        {
            Logger?.LogWarning("[自动化·空闲状态] 该触发器目前仅支持 Windows。");
            return;
        }

        _wasIdle = ReadIdleMilliseconds() >= Math.Max(1, Settings.IdleSeconds) * 1000L;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(() => PollLoopAsync(token), token);
    }

    public override void UnLoaded()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts != null)
        {
            try { cts.Cancel(); } catch { /* 忽略释放竞态 */ }
            cts.Dispose();
        }
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(Settings.PollSeconds, 1, 600)), token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            var idle = ReadIdleMilliseconds() >= Math.Max(1, Settings.IdleSeconds) * 1000L;
            if (idle == _wasIdle)
            {
                continue;
            }

            var wasIdle = _wasIdle;
            _wasIdle = idle;
            // 0 = 进入空闲；1 = 恢复活动。
            var shouldTrigger = Settings.Mode == 0 ? idle : wasIdle && !idle;
            if (!shouldTrigger)
            {
                continue;
            }

            Dispatcher.UIThread.Post(() =>
            {
                if (!token.IsCancellationRequested)
                {
                    Trigger();
                }
            });
        }
    }

    private static uint ReadIdleMilliseconds()
    {
        try
        {
            var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
            if (!GetLastInputInfo(ref info))
            {
                return 0;
            }

            return unchecked((uint)Environment.TickCount - info.Time);
        }
        catch
        {
            return 0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInputInfo info);
}
