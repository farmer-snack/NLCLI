using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.Controls.Components;

/// <summary>
/// 内存占用组件：显示系统物理内存使用率（每 10 秒刷新）。
/// Windows 与 Linux 可用；其它平台显示「内存未知」。
/// </summary>
[ComponentInfo("F3A1C2D4-5B6E-4F70-8A91-2C3D4E5F6A03", "内存占用", "\ue950", "显示系统物理内存使用率。")]
public partial class MemoryStatusComponent : ComponentBase, INotifyPropertyChanged
{
    private DispatcherTimer? _timer;
    private string _displayText = "…";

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

    public MemoryStatusComponent()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => Start();
        DetachedFromVisualTree += (_, _) => Stop();
    }

    private void Start()
    {
        Update();
        _timer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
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

    private void OnTick(object? sender, EventArgs e) => Update();

    private void Update() => DisplayText = ReadMemoryText();

    private static string ReadMemoryText()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
                if (GlobalMemoryStatusEx(ref status))
                {
                    return $"内存 {status.MemoryLoad}%";
                }
            }
            else if (OperatingSystem.IsLinux() && TryReadLinux(out var usedPercent))
            {
                return $"内存 {usedPercent}%";
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"读取内存占用失败：{ex.Message}");
        }

        return "内存未知";
    }

    #region Windows

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    #endregion

    #region Linux

    private static bool TryReadLinux(out int usedPercent)
    {
        usedPercent = 0;
        const string path = "/proc/meminfo";
        if (!File.Exists(path))
        {
            return false;
        }

        long totalKb = -1;
        long availableKb = -1;
        foreach (var line in File.ReadLines(path))
        {
            if (line.StartsWith("MemTotal:", StringComparison.Ordinal))
            {
                totalKb = ParseFirstNumber(line);
            }
            else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal))
            {
                availableKb = ParseFirstNumber(line);
            }

            if (totalKb > 0 && availableKb >= 0)
            {
                break;
            }
        }

        if (totalKb <= 0 || availableKb < 0)
        {
            return false;
        }

        usedPercent = (int)Math.Round((totalKb - availableKb) * 100.0 / totalKb);
        return true;
    }

    private static long ParseFirstNumber(string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 1; i < parts.Length; i++)
        {
            if (long.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }
        }

        return -1;
    }

    #endregion

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged(string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
