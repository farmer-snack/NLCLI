using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

using Avalonia.Threading;

using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.Controls.Components;

/// <summary>
/// CPU 使用率组件：显示系统总体 CPU 使用率（每 5 秒刷新）。
/// 支持 Windows 与 Linux；其它平台显示「CPU 未知」。
/// </summary>
[ComponentInfo("F3A1C2D4-5B6E-4F70-8A91-2C3D4E5F6A06", "CPU 使用率", "\ue950", "显示系统总体 CPU 使用率。")]
public partial class CpuUsageComponent : ComponentBase, INotifyPropertyChanged
{
    private DispatcherTimer? _timer;
    private string _displayText = "…";
    private ulong _prevIdle;
    private ulong _prevTotal;
    private bool _hasBaseline;

    public string DisplayText
    {
        get => _displayText;
        private set
        {
            if (value == _displayText) return;
            _displayText = value;
            OnPropertyChanged(nameof(DisplayText));
        }
    }

    public CpuUsageComponent()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => Start();
        DetachedFromVisualTree += (_, _) => Stop();
    }

    private void Start()
    {
        // 先取一次基线，5 秒后再计算差值。
        _hasBaseline = TrySample(out _prevIdle, out _prevTotal);
        _timer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _timer.Tick -= OnTick;
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private void Stop()
    {
        if (_timer == null) return;
        _timer.Tick -= OnTick;
        _timer.Stop();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!TrySample(out var idle, out var total))
        {
            DisplayText = "CPU 未知";
            return;
        }

        if (!_hasBaseline)
        {
            _prevIdle = idle;
            _prevTotal = total;
            _hasBaseline = true;
            return;
        }

        var totalDelta = total - _prevTotal;
        var idleDelta = idle - _prevIdle;
        _prevIdle = idle;
        _prevTotal = total;
        if (totalDelta == 0)
        {
            return;
        }

        var usage = (1.0 - (double)idleDelta / totalDelta) * 100.0;
        usage = Math.Clamp(usage, 0, 100);
        DisplayText = string.Format(CultureInfo.InvariantCulture, "CPU {0:0}%", usage);
    }

    private static bool TrySample(out ulong idle, out ulong total)
    {
        idle = 0;
        total = 0;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                if (!GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
                {
                    return false;
                }

                var idleTicks = ToUInt64(idleTime);
                var kernelTicks = ToUInt64(kernelTime);
                var userTicks = ToUInt64(userTime);
                idle = idleTicks;
                total = kernelTicks + userTicks;
                return total > 0;
            }

            if (OperatingSystem.IsLinux() && File.Exists("/proc/stat"))
            {
                var firstLine = File.ReadLines("/proc/stat").FirstOrDefault();
                if (firstLine == null || !firstLine.StartsWith("cpu ", StringComparison.Ordinal))
                {
                    return false;
                }

                var parts = firstLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 5)
                {
                    return false;
                }

                // user nice system idle iowait irq softirq steal
                ulong sum = 0;
                ulong idleSum = 0;
                var count = Math.Min(parts.Length, 9);
                for (var i = 1; i < count; i++)
                {
                    if (!ulong.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                    {
                        return false;
                    }

                    sum += value;
                    if (i == 4 || i == 5)
                    {
                        idleSum += value;
                    }
                }

                idle = idleSum;
                total = sum;
                return total > 0;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"读取 CPU 使用率失败：{ex.Message}");
        }

        return false;
    }

    private static ulong ToUInt64(FileTime time) => ((ulong)time.High << 32) | time.Low;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged(string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
