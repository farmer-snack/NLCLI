using System;
using System.ComponentModel;
using System.Net.NetworkInformation;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.Controls.Components;

/// <summary>
/// 网络状态组件：显示当前网络是否在线（每 5 秒刷新）。
/// </summary>
[ComponentInfo("F3A1C2D4-5B6E-4F70-8A91-2C3D4E5F6A02", "网络状态", "\ue774", "显示当前网络是否在线。")]
public partial class NetworkStatusComponent : ComponentBase, INotifyPropertyChanged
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

    public NetworkStatusComponent()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => Start();
        DetachedFromVisualTree += (_, _) => Stop();
    }

    private void Start()
    {
        Update();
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

    private void OnTick(object? sender, EventArgs e) => Update();

    private void Update()
    {
        bool available;
        try
        {
            available = NetworkInterface.GetIsNetworkAvailable();
        }
        catch
        {
            available = false;
        }

        DisplayText = available ? "在线" : "离线";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged(string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
