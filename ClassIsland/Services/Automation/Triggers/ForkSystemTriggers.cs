using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Threading;

using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Attributes;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Shared;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.Automation.Triggers;

/// <summary>
/// 「进程启动或退出时」触发器：轮询指定进程是否在运行，出现/消失时触发。
/// 适合做「某程序启动后自动切换模式」「某程序退出后自动恢复」这类联动。
/// </summary>
[TriggerInfo("classisland.fork.processChanged", "进程启动或退出时", "\ue7ba")]
public class ProcessChangedTrigger : TriggerBase<ProcessChangedTriggerSettings>
{
    private CancellationTokenSource? _cts;
    private volatile bool _wasRunning;

    private ILogger<ProcessChangedTrigger>? Logger => IAppHost.TryGetService<ILogger<ProcessChangedTrigger>>();

    public override void Loaded()
    {
        UnLoaded();
        var name = NormalizeProcessName(Settings.ProcessName);
        if (string.IsNullOrEmpty(name))
        {
            Logger?.LogWarning("[自动化·进程变化] 未指定进程名，触发器不会触发。");
            return;
        }

        _wasRunning = IsProcessRunning(name);
        Settings.PropertyChanged -= SettingsOnPropertyChanged;
        Settings.PropertyChanged += SettingsOnPropertyChanged;

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(() => PollLoopAsync(token), token);
    }

    public override void UnLoaded()
    {
        Settings.PropertyChanged -= SettingsOnPropertyChanged;
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts != null)
        {
            try
            {
                cts.Cancel();
            }
            catch
            {
                // 忽略释放竞态。
            }

            cts.Dispose();
        }
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ProcessChangedTriggerSettings.ProcessName) or nameof(ProcessChangedTriggerSettings.Mode)
            or nameof(ProcessChangedTriggerSettings.PollMilliseconds) or null)
        {
            // 进程名或参数变化时重新建立基线，避免把「改配置」误判成进程变化。
            var name = NormalizeProcessName(Settings.ProcessName);
            _wasRunning = !string.IsNullOrEmpty(name) && IsProcessRunning(name);
        }
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                var interval = Math.Clamp(Settings.PollMilliseconds, 200, 60000);
                await Task.Delay(interval, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                var name = NormalizeProcessName(Settings.ProcessName);
                var running = !string.IsNullOrEmpty(name) && IsProcessRunning(name);
                if (running == _wasRunning)
                {
                    continue;
                }

                var started = running;
                _wasRunning = running;
                // 0 = 任意；1 = 仅启动；2 = 仅退出。
                if (Settings.Mode == 1 && !started)
                {
                    continue;
                }

                if (Settings.Mode == 2 && started)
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
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Logger?.LogDebug(ex, "[自动化·进程变化] 轮询失败。");
            }
        }
    }

    private static string NormalizeProcessName(string? value)
    {
        var text = (value ?? "").Trim().Trim('"');
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        try
        {
            return Path.GetFileNameWithoutExtension(text);
        }
        catch
        {
            return text;
        }
    }

    private static bool IsProcessRunning(string name)
    {
        try
        {
            var processes = Process.GetProcessesByName(name);
            var running = processes.Length > 0;
            foreach (var process in processes)
            {
                process.Dispose();
            }

            return running;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            return false;
        }
    }
}

/// <summary>
/// 「电量阈值时」触发器：电量低于/高于指定百分比时触发（跨过低阈值时触发一次）。
/// 无电池或无法读取电量的设备上不会触发。
/// </summary>
[TriggerInfo("classisland.fork.batteryThreshold", "电量阈值时", "\ue83f")]
public class BatteryThresholdTrigger : TriggerBase<BatteryThresholdTriggerSettings>
{
    private CancellationTokenSource? _cts;
    private volatile bool _lastCondition;

    private ILogger<BatteryThresholdTrigger>? Logger => IAppHost.TryGetService<ILogger<BatteryThresholdTrigger>>();

    public override void Loaded()
    {
        UnLoaded();
        var (hasBattery, percent) = ReadBattery();
        _lastCondition = hasBattery && IsConditionMet(percent);
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(() => PollLoopAsync(token), token);
    }

    public override void UnLoaded()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts != null)
        {
            try
            {
                cts.Cancel();
            }
            catch
            {
                // 忽略释放竞态。
            }

            cts.Dispose();
        }
    }

    private bool IsConditionMet(int percent)
    {
        var threshold = Math.Clamp(Settings.Threshold, 0, 100);
        // 0 = 低于阈值；1 = 高于阈值。
        return Settings.Mode == 1 ? percent > threshold : percent < threshold;
    }

    private (bool HasBattery, int Percent) ReadBattery()
    {
        try
        {
            return ForkSystemInfo.TryGetBatteryPercent(out var percent, out _)
                ? (true, percent)
                : (false, 0);
        }
        catch (Exception ex)
        {
            Logger?.LogDebug(ex, "[自动化·电量阈值] 读取电量失败。");
            return (false, 0);
        }
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                var interval = Math.Clamp(Settings.CheckSeconds, 5, 3600);
                await Task.Delay(TimeSpan.FromSeconds(interval), token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            var (hasBattery, percent) = ReadBattery();
            if (!hasBattery)
            {
                _lastCondition = false;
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
/// 「提醒开始或结束时」触发器：提醒宿主开始/结束播放提醒时触发。
/// 适合在开始提醒时静音其它音频、结束时恢复等场景。
/// </summary>
[TriggerInfo("classisland.fork.notificationPlaying", "提醒开始或结束时", "\ue7e7")]
public class NotificationPlayingTrigger : TriggerBase<NotificationPlayingTriggerSettings>
{
    private INotificationHostService? _hostService;
    private bool _wasPlaying;
    private bool _isLoaded;

    public override void Loaded()
    {
        UnLoaded();
        _isLoaded = true;
        _hostService = IAppHost.TryGetService<INotificationHostService>();
        if (_hostService == null)
        {
            return;
        }

        _wasPlaying = _hostService.IsNotificationsPlaying;
        _hostService.PropertyChanged -= HostServiceOnPropertyChanged;
        _hostService.PropertyChanged += HostServiceOnPropertyChanged;
    }

    public override void UnLoaded()
    {
        _isLoaded = false;
        if (_hostService != null)
        {
            _hostService.PropertyChanged -= HostServiceOnPropertyChanged;
            _hostService = null;
        }
    }

    private void HostServiceOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_isLoaded || e.PropertyName != nameof(INotificationHostService.IsNotificationsPlaying))
        {
            return;
        }

        var service = _hostService;
        if (service == null)
        {
            return;
        }

        var playing = service.IsNotificationsPlaying;
        if (playing == _wasPlaying)
        {
            return;
        }

        _wasPlaying = playing;
        // 0 = 任意；1 = 开始；2 = 结束。
        if ((Settings.Mode == 1 && !playing) || (Settings.Mode == 2 && playing))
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

/// <summary>
/// 「前台窗口变化时」触发器：当前前台窗口的进程/标题变化时触发（当前仅 Windows）。
/// 可按进程名过滤（逗号分隔），留空表示任意进程。
/// </summary>
[TriggerInfo("classisland.fork.foregroundWindowChanged", "前台窗口变化时", "\ue7ba")]
public class ForegroundWindowChangedTrigger : TriggerBase<ForegroundWindowChangedTriggerSettings>
{
    private CancellationTokenSource? _cts;
    private string _lastSignature = "";
    private ILogger<ForegroundWindowChangedTrigger>? Logger => IAppHost.TryGetService<ILogger<ForegroundWindowChangedTrigger>>();

    public override void Loaded()
    {
        UnLoaded();
        if (!OperatingSystem.IsWindows())
        {
            Logger?.LogWarning("[自动化·前台窗口变化] 该触发器目前仅支持 Windows，当前平台不会触发。");
            return;
        }

        _lastSignature = ReadSignature(out _);
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(() => PollLoopAsync(token), token);
    }

    public override void UnLoaded()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        if (cts != null)
        {
            try
            {
                cts.Cancel();
            }
            catch
            {
                // 忽略释放竞态。
            }

            cts.Dispose();
        }
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(Math.Clamp(Settings.PollMilliseconds, 200, 60000), token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            var signature = ReadSignature(out var processName);
            if (signature == _lastSignature)
            {
                continue;
            }

            _lastSignature = signature;
            if (!MatchesFilter(processName))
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

    private bool MatchesFilter(string processName)
    {
        var filter = Settings.ProcessFilter?.Trim();
        if (string.IsNullOrEmpty(filter))
        {
            return true;
        }

        return filter
            .Split(new[] { ',', '，', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(name => string.Equals(Path.GetFileNameWithoutExtension(name), processName,
                StringComparison.OrdinalIgnoreCase));
    }

    private static string ReadSignature(out string processName)
    {
        processName = "";
        try
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
            {
                return "";
            }

            GetWindowThreadProcessId(hwnd, out var pid);
            string title = "";
            var length = GetWindowTextLength(hwnd);
            if (length > 0)
            {
                var sb = new System.Text.StringBuilder(length + 1);
                GetWindowTextW(hwnd, sb, sb.Capacity);
                title = sb.ToString();
            }

            if (pid != 0)
            {
                try
                {
                    using var process = Process.GetProcessById((int)pid);
                    processName = process.ProcessName;
                }
                catch
                {
                    // 进程已退出等，忽略。
                }
            }

            return $"{hwnd}|{pid}|{processName}|{title}";
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"读取前台窗口失败：{ex.Message}");
            return "";
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "GetWindowTextLengthW")]
    private static extern int GetWindowTextLength(IntPtr hwnd);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "GetWindowTextW")]
    private static extern int GetWindowTextW(IntPtr hwnd, System.Text.StringBuilder buffer, int maxCount);
}
