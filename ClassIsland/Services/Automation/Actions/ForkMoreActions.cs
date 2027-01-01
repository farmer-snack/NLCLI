using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Threading;

using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Abstractions.Services.SpeechService;
using ClassIsland.Core.Attributes;
using ClassIsland.Models.Actions;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Platforms.Abstraction.Enums;
using ClassIsland.Shared;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.Automation.Actions;

/// <summary>
/// 「发送 UDP 数据报」行动：向指定主机与端口发送 UTF-8 文本。
/// 适合联动局域网设备（单片机、智能家居、本地唤醒脚本等）。
/// </summary>
[ActionInfo("classisland.fork.sendUdp", "发送 UDP 数据报", "\ue774", addDefaultToMenu: false)]
public class UdpSendAction : ActionBase<UdpSendActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var host = ForkTextTemplateHelper.Expand(Settings.Host).Trim();
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException("未指定目标主机。");
        }

        var port = Settings.Port;
        if (port is < 1 or > 65535)
        {
            throw new InvalidOperationException("端口必须在 1 ~ 65535 之间。");
        }

        var message = ForkTextTemplateHelper.Expand(Settings.Message);
        var bytes = Encoding.UTF8.GetBytes(message);

        IPAddress address;
        if (!IPAddress.TryParse(host, out var parsed))
        {
            var addresses = await Dns.GetHostAddressesAsync(host, InterruptCancellationToken);
            address = addresses.FirstOrDefault() ?? throw new InvalidOperationException($"无法解析主机：{host}");
        }
        else
        {
            address = parsed;
        }

        using var client = new UdpClient();
        await client.SendAsync(bytes, new IPEndPoint(address, port), InterruptCancellationToken);
    }
}

/// <summary>
/// 「压缩或解压文件」行动：把目录压缩为 zip，或把 zip 解压到目录。
/// </summary>
[ActionInfo("classisland.fork.zip", "压缩或解压文件", "\ue8a9", addDefaultToMenu: false)]
public class ZipAction : ActionBase<ZipActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var sourceText = Environment.ExpandEnvironmentVariables(
            ForkTextTemplateHelper.Expand(Settings.Source).Trim());
        var destinationText = Environment.ExpandEnvironmentVariables(
            ForkTextTemplateHelper.Expand(Settings.Destination).Trim());
        if (string.IsNullOrWhiteSpace(sourceText) || string.IsNullOrWhiteSpace(destinationText))
        {
            throw new InvalidOperationException("未指定源路径或目标路径。");
        }

        var source = Path.GetFullPath(sourceText);
        await Task.Run(() =>
        {
            if (Settings.Operation == 0)
            {
                if (!Directory.Exists(source))
                {
                    throw new DirectoryNotFoundException($"找不到要压缩的目录：{source}");
                }

                var zipPath = Path.GetFullPath(destinationText);
                if (Directory.Exists(zipPath) || zipPath.EndsWith(Path.DirectorySeparatorChar)
                    || zipPath.EndsWith('/'))
                {
                    zipPath = Path.Combine(zipPath, Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar)) + ".zip");
                }
                else if (string.IsNullOrEmpty(Path.GetExtension(zipPath)))
                {
                    zipPath += ".zip";
                }

                var parent = Path.GetDirectoryName(zipPath);
                if (!string.IsNullOrEmpty(parent))
                {
                    Directory.CreateDirectory(parent);
                }

                if (File.Exists(zipPath))
                {
                    if (!Settings.Overwrite)
                    {
                        throw new IOException($"目标压缩包已存在：{zipPath}");
                    }

                    File.Delete(zipPath);
                }

                ZipFile.CreateFromDirectory(source, zipPath, CompressionLevel.Optimal, includeBaseDirectory: false);
            }
            else
            {
                if (!File.Exists(source))
                {
                    throw new FileNotFoundException($"找不到要解压的文件：{source}");
                }

                var destDir = Path.GetFullPath(destinationText);
                Directory.CreateDirectory(destDir);
                ZipFile.ExtractToDirectory(source, destDir, Settings.Overwrite);
            }
        }, InterruptCancellationToken);
    }
}

/// <summary>
/// 「设置主界面置顶」行动：把主界面置顶、取消置顶或切换。
/// </summary>
[ActionInfo("classisland.fork.mainWindowTopmost", "设置主界面置顶", "\ue72e", addDefaultToMenu: false)]
public class MainWindowTopmostAction : ActionBase<MainWindowTopmostActionSettings>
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

            var topmost = Settings.Mode switch
            {
                0 => true,
                1 => false,
                _ => !window.Topmost
            };
            window.Topmost = topmost;
            PlatformServices.WindowPlatformService.SetWindowFeature(window, WindowFeatures.Topmost, topmost);
        });
    }
}

/// <summary>
/// 「系统睡眠或休眠」行动：让系统进入睡眠或休眠状态。
/// 休眠目前仅 Windows 支持。
/// </summary>
[ActionInfo("classisland.fork.systemSleep", "系统睡眠或休眠", "\ue823", addDefaultToMenu: false)]
public class SystemSleepAction : ActionBase<SystemSleepActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var hibernate = Settings.Mode == 1;
        if (OperatingSystem.IsWindows())
        {
            if (!SetSuspendState(hibernate, false, false))
            {
                throw new InvalidOperationException("调用系统电源接口失败。");
            }

            return;
        }

        if (OperatingSystem.IsLinux())
        {
            RunCommand("systemctl", hibernate ? "hibernate" : "suspend");
            return;
        }

        if (OperatingSystem.IsMacOS())
        {
            if (hibernate)
            {
                throw new PlatformNotSupportedException("macOS 暂不支持休眠。");
            }

            RunCommand("pmset", "sleepnow");
            return;
        }

        throw new PlatformNotSupportedException("当前平台不支持睡眠或休眠。");
    }

    private static void RunCommand(string fileName, string argument)
    {
        var psi = new ProcessStartInfo(fileName, argument)
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var process = Process.Start(psi)
                            ?? throw new InvalidOperationException($"无法启动命令：{fileName}");
        if (!process.WaitForExit(5000))
        {
            return;
        }

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"{fileName} {argument} 失败（退出码 {process.ExitCode}）。");
        }
    }

    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);
}

/// <summary>
/// 「清空朗读队列」行动：停止当前与排队中的朗读内容。
/// </summary>
[ActionInfo("classisland.fork.clearSpeech", "清空朗读队列", "\ue767", addDefaultToMenu: false)]
public class ClearSpeechAction : ActionBase<ClearSpeechActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();
        var speechService = IAppHost.TryGetService<ISpeechService>();
        if (speechService == null)
        {
            throw new InvalidOperationException("当前没有可用的语音服务。");
        }

        speechService.ClearSpeechQueue();
    }
}

/// <summary>
/// 「读取剪贴板到文件」行动：读取系统剪贴板文本并写入（或追加到）指定文件。
/// </summary>
[ActionInfo("classisland.fork.readClipboard", "读取剪贴板到文件", "\ue8c8", addDefaultToMenu: false)]
public class ReadClipboardAction : ActionBase<ReadClipboardActionSettings>
{
    private ILogger<ReadClipboardAction>? Logger => IAppHost.TryGetService<ILogger<ReadClipboardAction>>();

    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var filePath = Environment.ExpandEnvironmentVariables(ForkTextTemplateHelper.Expand(Settings.FilePath).Trim());
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new InvalidOperationException("未指定要保存的文件路径。");
        }

        string text = "";
        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var window = AppBase.Current.MainWindow;
            var clipboard = window != null ? TopLevel.GetTopLevel(window)?.Clipboard : null;
            if (clipboard == null)
            {
                throw new InvalidOperationException("当前环境无法访问剪贴板。");
            }

            text = await clipboard.TryGetTextAsync() ?? "";
        });

        var fullPath = Path.GetFullPath(filePath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        if (Settings.Append)
        {
            await File.AppendAllTextAsync(fullPath, text, new UTF8Encoding(false));
        }
        else
        {
            await File.WriteAllTextAsync(fullPath, text, new UTF8Encoding(false));
        }

        Logger?.LogInformation("[自动化·读取剪贴板] 已写入 {Length} 个字符到 {Path}", text.Length, fullPath);
    }
}
