using Avalonia.Controls;
using Avalonia.Interactivity;

using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums.SettingsWindow;
using ClassIsland.Models.Debugging;
using ClassIsland.Shared;
using ClassIsland.ViewModels.SettingsPages;

namespace ClassIsland.Views.SettingPages;

/// <summary>
/// 「变量调试」设置页：列出并编辑 Settings.json 中的全部配置变量。
/// fork 维护工具已移至「NLCLI 工具箱」，改动记录与反馈引导已移至「关于 NLCLI」。
/// </summary>
[SettingsPageInfo(PageId, "变量调试", "\ue943", "\ue942", SettingsPageCategory.Debug)]
public partial class ConfigDebugSettingsPage : SettingsPageBase
{
    /// <summary>
    /// 本页面的注册 ID。设置窗口会用它做例外处理：本页不受「启用调试菜单」开关影响，始终显示。
    /// </summary>
    public const string PageId = "config-debug";

    public ConfigDebugSettingsViewModel ViewModel { get; } = IAppHost.GetService<ConfigDebugSettingsViewModel>();

    public ConfigDebugSettingsPage()
    {
        InitializeComponent();
        DataContext = this;
    }

    private void ButtonResetVariable_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ConfigVariableItem item })
        {
            ViewModel.ResetVariable(item);
        }
    }

    private void ButtonRestart_OnClick(object? sender, RoutedEventArgs e)
    {
        RequestRestart();
    }

    private void ConfigDebugSettingsPage_OnLoaded(object? sender, RoutedEventArgs e)
    {
        // 页面可能被缓存复用，先确保订阅变量变更；分支探测已移至工具箱页按需执行。
        ViewModel.EnsureSubscribed();
    }

    private void ConfigDebugSettingsPage_OnUnloaded(object? sender, RoutedEventArgs e)
    {
        ViewModel.Dispose();
    }
}
