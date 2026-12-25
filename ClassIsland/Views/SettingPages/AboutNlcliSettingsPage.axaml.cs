using System;
using System.Diagnostics;

using Avalonia.Controls;
using Avalonia.Interactivity;

using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums.SettingsWindow;
using ClassIsland.Shared;
using ClassIsland.Services;

namespace ClassIsland.Views.SettingPages;

/// <summary>
/// 「关于 NLCLI」设置页：fork 说明、fixxed.txt 完整改动记录、反馈引导与官方调试入口开关。
/// </summary>
[SettingsPageInfo(PageId, "关于 NLCLI", "\ue9e4", "\ue9e3", SettingsPageCategory.About)]
public partial class AboutNlcliSettingsPage : SettingsPageBase
{
    public const string PageId = "nlcli-about";

    public SettingsService SettingsService { get; } = IAppHost.GetService<SettingsService>();

    public AboutNlcliSettingsPage()
    {
        InitializeComponent();
        DataContext = this;
    }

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
