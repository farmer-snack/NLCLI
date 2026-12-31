using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.Controls.Components;

/// <summary>
/// 电池电量组件：显示设备电池百分比与充电状态（每 30 秒刷新）。
/// 台式机等没有电池的设备显示「无电池」。
/// </summary>
[ComponentInfo("F3A1C2D4-5B6E-4F70-8A91-2C3D4E5F6A01", "电池电量", "\ue80c", "显示设备电池电量与充电状态。")]
public partial class BatteryComponent : ComponentBase, INotifyPropertyChanged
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

    public BatteryComponent()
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

    private void Update() => DisplayText = ReadBatteryText();

    private static string ReadBatteryText()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                return ReadWindows();
            }

            if (OperatingSystem.IsLinux())
            {
                return ReadLinux();
            }

            if (OperatingSystem.IsMacOS())
            {
                return ReadMac();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"读取电量失败：{ex.Message}");
        }

        return "电量未知";
    }

    #region Windows

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    private static string ReadWindows()
    {
        if (!GetSystemPowerStatus(out var status))
        {
            return "电量未知";
        }

        // BatteryFlag: 128 = 无系统电池，255 = 未知。
        if (status.BatteryFlag == 128 || status.BatteryFlag == 255)
        {
            return "无电池";
        }

        if (status.BatteryLifePercent == 255)
        {
            return "电量未知";
        }

        var charging = status.ACLineStatus == 1;
        return $"{status.BatteryLifePercent}%{(charging ? " ⚡" : "")}";
    }

    #endregion

    #region Linux

    private static string ReadLinux()
    {
        const string root = "/sys/class/power_supply";
        if (!Directory.Exists(root))
        {
            return "无电池";
        }

        foreach (var dir in Directory.EnumerateDirectories(root).Where(d => Path.GetFileName(d).StartsWith("BAT", StringComparison.OrdinalIgnoreCase)))
        {
            var capacityPath = Path.Combine(dir, "capacity");
            if (!File.Exists(capacityPath))
            {
                continue;
            }

            var capacityText = File.ReadAllText(capacityPath).Trim();
            if (!int.TryParse(capacityText, out var percent))
            {
                continue;
            }

            var statusPath = Path.Combine(dir, "status");
            var status = File.Exists(statusPath) ? File.ReadAllText(statusPath).Trim() : "";
            var charging = status.Equals("Charging", StringComparison.OrdinalIgnoreCase)
                           || status.Equals("Full", StringComparison.OrdinalIgnoreCase);
            return $"{percent}%{(charging ? " ⚡" : "")}";
        }

        return "无电池";
    }

    #endregion

    #region macOS

    private static readonly Regex MacBatteryPattern =
        new(@"(\d+)%;\s*([^;]+)", RegexOptions.Compiled);

    private static string ReadMac()
    {
        var psi = new ProcessStartInfo("pmset", "-g batt")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var process = Process.Start(psi);
        if (process == null)
        {
            return "电量未知";
        }

        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(2000);
        var match = MacBatteryPattern.Match(output);
        if (!match.Success)
        {
            return "无电池";
        }

        var charging = match.Groups[2].Value.Contains("charging", StringComparison.OrdinalIgnoreCase)
                       || match.Groups[2].Value.Contains("charged", StringComparison.OrdinalIgnoreCase);
        return $"{match.Groups[1].Value}%{(charging ? " ⚡" : "")}";
    }

    #endregion

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged(string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
