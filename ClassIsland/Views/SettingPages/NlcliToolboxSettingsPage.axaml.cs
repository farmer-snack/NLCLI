using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

using Avalonia.Controls;
using Avalonia.Interactivity;

using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums.SettingsWindow;
using ClassIsland.Shared;
using ClassIsland.ViewModels.SettingsPages;

namespace ClassIsland.Views.SettingPages;

/// <summary>
/// 「NLCLI 工具箱」设置页：集中 fork 维护工具（更新编译、原生库修复、问题反馈与自检）。
/// 与「变量调试」页共用同一个单例 <see cref="ConfigDebugSettingsViewModel"/>，
/// 因此在更新编译过程中切走再回来，进度、日志与运行状态都不丢失。
/// </summary>
[SettingsPageInfo(PageId, "NLCLI 工具箱", "\ue943", "\ue942", SettingsPageCategory.Internal)]
public partial class NlcliToolboxSettingsPage : SettingsPageBase
{
    public const string PageId = "nlcli-toolbox";

    public ConfigDebugSettingsViewModel ViewModel { get; } = IAppHost.GetService<ConfigDebugSettingsViewModel>();

    public NlcliToolboxSettingsPage()
    {
        InitializeComponent();
        DataContext = this;
    }

    private void ViewModelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ConfigDebugSettingsViewModel.DevelopmentUpdateLog))
        {
            return;
        }
        DevelopmentUpdateLogBox.CaretIndex = DevelopmentUpdateLogBox.Text?.Length ?? 0;
    }

    private void NlcliToolboxSettingsPage_OnLoaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= ViewModelOnPropertyChanged;
        ViewModel.PropertyChanged += ViewModelOnPropertyChanged;
    }

    private void NlcliToolboxSettingsPage_OnUnloaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= ViewModelOnPropertyChanged;
    }

    private async void ButtonDevelopmentUpdate_OnClick(object? sender, RoutedEventArgs e) =>
        await ViewModel.StartDevelopmentUpdateAsync();

    private async void ButtonPublish_OnClick(object? sender, RoutedEventArgs e) =>
        await ViewModel.StartPublishAsync();

    private async void ButtonRefreshRemoteBranches_OnClick(object? sender, RoutedEventArgs e) =>
        await ViewModel.RefreshRemoteBranchesAsync();

    private void ButtonCancelDevelopmentUpdate_OnClick(object? sender, RoutedEventArgs e) =>
        ViewModel.CancelDevelopmentUpdate();

    private async void ButtonCheckNativeDependencies_OnClick(object? sender, RoutedEventArgs e) =>
        await ViewModel.CheckNativeDependenciesAsync();

    private async void ButtonRepairNativeDependencies_OnClick(object? sender, RoutedEventArgs e) =>
        await ViewModel.RepairNativeDependenciesAsync();

    private void ButtonOpenRuntimesDirectory_OnClick(object? sender, RoutedEventArgs e)
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "runtimes");
        if (!Directory.Exists(directory))
        {
            directory = AppContext.BaseDirectory;
        }
        try
        {
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo(directory) { UseShellExecute = true });
            else if (OperatingSystem.IsMacOS())
                Process.Start("open", directory);
            else
                Process.Start("xdg-open", directory);
        }
        catch
        {
            // 打不开文件管理器时忽略，路径会显示在状态文本里。
        }
    }

    private async void ButtonStartFeedback_OnClick(object? sender, RoutedEventArgs e) =>
        await ViewModel.StartFeedbackAsync();

    private void ButtonCancelFeedback_OnClick(object? sender, RoutedEventArgs e) =>
        ViewModel.CancelFeedback();

    private async void ButtonResetFeedback_OnClick(object? sender, RoutedEventArgs e) =>
        await ViewModel.ResetFeedbackAsync();

    private async void ButtonSelfCheck_OnClick(object? sender, RoutedEventArgs e) =>
        await ViewModel.RunSelfCheckAsync();

    private void HyperlinkOpenLink_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: string url } || string.IsNullOrWhiteSpace(url))
            return;
        try
        {
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            else if (OperatingSystem.IsMacOS())
                Process.Start("open", url);
            else
                Process.Start("xdg-open", url);
        }
        catch
        {
            // 打不开浏览器时忽略；页面上的完整地址可以直接复制。
        }
    }
}
