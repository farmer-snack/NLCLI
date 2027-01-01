using System;
using System.ComponentModel;

using Avalonia.Threading;

using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.Controls.Components;

/// <summary>
/// 今日进度组件：显示今天已经过去的百分比（每 60 秒刷新）。
/// </summary>
[ComponentInfo("F3A1C2D4-5B6E-4F70-8A91-2C3D4E5F6A07", "今日进度", "\ue916", "显示今天已经过去的百分比。")]
public partial class TodayProgressComponent : ComponentBase, INotifyPropertyChanged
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

    public TodayProgressComponent()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => Start();
        DetachedFromVisualTree += (_, _) => Stop();
    }

    private void Start()
    {
        Update();
        _timer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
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

    private void Update()
    {
        var now = DateTime.Now;
        var elapsed = now.TimeOfDay.TotalSeconds;
        var percent = (int)Math.Floor(Math.Clamp(elapsed / 86400.0 * 100.0, 0, 100));
        var remaining = TimeSpan.FromSeconds(Math.Max(0, 86400 - elapsed));
        DisplayText = $"今日 {percent}% · 剩 {(int)remaining.TotalHours} 小时 {remaining.Minutes} 分";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged(string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
