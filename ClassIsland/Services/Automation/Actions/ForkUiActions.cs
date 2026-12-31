using System;
using System.IO;
using System.Threading.Tasks;

using Avalonia.Threading;

using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;
using ClassIsland.Models.Actions;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Shared;

namespace ClassIsland.Services.Automation.Actions;

/// <summary>
/// 「发送系统通知」行动：通过系统级通知（桌面 toast）显示标题与内容。
/// 与官方「显示提醒」不同，这里不经过主界面提醒宿主，适合静默场景或程序在后台时。
/// </summary>
[ActionInfo("classisland.fork.desktopToast", "发送系统通知", "\ue7e7", addDefaultToMenu: false)]
public class DesktopToastAction : ActionBase<DesktopToastActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var title = ForkTextTemplateHelper.Expand(Settings.Title).Trim();
        var content = ForkTextTemplateHelper.Expand(Settings.Content);
        if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(content))
        {
            return;
        }

        await PlatformServices.DesktopToastService.ShowToastAsync(title, content);
    }
}

/// <summary>
/// 「显示/隐藏主界面」行动：控制主窗口的可见性。
/// </summary>
[ActionInfo("classisland.fork.mainWindowVisibility", "显示或隐藏主界面", "\ue7e7", addDefaultToMenu: false)]
public class MainWindowVisibilityAction : ActionBase<MainWindowVisibilityActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var window = AppBase.Current.MainWindow;
            if (window == null)
            {
                return;
            }

            switch (Settings.Mode)
            {
                case 0:
                    window.Show();
                    break;
                case 1:
                    window.Hide();
                    break;
                default:
                    if (window.IsVisible)
                    {
                        window.Hide();
                    }
                    else
                    {
                        window.Show();
                    }

                    break;
            }
        });
    }
}

/// <summary>
/// 「截屏并保存」行动：截取整个虚拟屏幕并保存为 PNG（当前支持 Windows）。
/// 路径支持占位符，留空时保存到「图片」目录下以时间戳命名。
/// </summary>
[ActionInfo("classisland.fork.screenshot", "截屏并保存", "\ue722", addDefaultToMenu: false)]
public class ScreenshotAction : ActionBase<ScreenshotActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("截屏行动目前仅支持 Windows。");
        }

        var png = FeedbackWin32.CaptureVirtualScreen();
        if (png == null || png.Length == 0)
        {
            throw new InvalidOperationException("截屏失败（无法获取屏幕画面）。");
        }

        var path = ForkTextTemplateHelper.Expand(Settings.FilePath).Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            if (string.IsNullOrWhiteSpace(pictures))
            {
                pictures = Path.GetTempPath();
            }

            path = Path.Combine(pictures, "ClassIsland", $"{DateTime.Now:yyyyMMdd_HHmmss}.png");
        }
        else
        {
            path = Environment.ExpandEnvironmentVariables(path);
        }

        // 扩展名不是 .png 时补默认文件名，避免写入目录失败。
        if (Directory.Exists(path) || path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith('/'))
        {
            path = Path.Combine(path, $"{DateTime.Now:yyyyMMdd_HHmmss}.png");
        }

        var fullPath = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        await File.WriteAllBytesAsync(fullPath, png);
    }
}
