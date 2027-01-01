using System;
using System.ComponentModel;

using Avalonia.Threading;

using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.Controls.Components;

/// <summary>
/// 系统运行时间组件：显示自系统启动以来的时长（每 30 秒刷新）。
/// </summary>
[ComponentInfo("F3A1C2D4-5B6E-4F70-8A91-2C3D4E5F6A05", "系统运行时间", "\ue916", "显示系统已运行的时长。")]
public partial class SystemUptimeComponent : ComponentBase, INotifyPropertyChanged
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

    public SystemUptimeComponent()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => Start();
        DetachedFromVisualTree += (_, _) => Stop();
    }

    private void Start()
    {
        Update();
        _timer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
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

    private void Update() => DisplayText = ReadUptimeText();

    private static string ReadUptimeText()
    {
        try
        {
            var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
            if (uptime.TotalDays >= 1)
            {
                return $"{(int)uptime.TotalDays} 天 {uptime.Hours} 小时";
            }

            if (uptime.TotalHours >= 1)
            {
                return $"{uptime.Hours} 小时 {uptime.Minutes} 分钟";
            }

            return $"{Math.Max(1, uptime.Minutes)} 分钟";
        }
        catch
        {
            return "运行时间未知";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged(string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
