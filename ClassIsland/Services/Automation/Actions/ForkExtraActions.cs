using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;
using ClassIsland.Models.Actions;
using ClassIsland.Shared;
using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.Automation.Actions;

/// <summary>
/// 「打开文件、文件夹或网址」行动：用系统默认程序打开目标。
/// </summary>
[ActionInfo("classisland.fork.openPath", "打开文件或网址", "\ue8a7", addDefaultToMenu: false)]
public class OpenPathAction : ActionBase<OpenPathActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var target = ForkTextTemplateHelper.Expand(Settings.Target).Trim();
        if (string.IsNullOrWhiteSpace(target))
        {
            throw new InvalidOperationException("未指定要打开的文件、文件夹或网址。");
        }

        if (!IsUrl(target))
        {
            target = Environment.ExpandEnvironmentVariables(target);
        }

        Process.Start(new ProcessStartInfo(target)
        {
            UseShellExecute = true
        });
    }

    private static bool IsUrl(string target) =>
        target.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || target.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
        || target.StartsWith("file://", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// 「文件操作」行动：复制、移动、删除文件/目录，或新建目录。
/// 源与目标路径支持占位符。
/// </summary>
[ActionInfo("classisland.fork.fileOperation", "文件操作", "\ue7c3", addDefaultToMenu: false)]
public class FileOperationAction : ActionBase<FileOperationActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var source = Environment.ExpandEnvironmentVariables(ForkTextTemplateHelper.Expand(Settings.Source).Trim());
        if (string.IsNullOrWhiteSpace(source))
        {
            throw new InvalidOperationException("未指定源文件或目录路径。");
        }

        source = Path.GetFullPath(source);
        var destination = Environment.ExpandEnvironmentVariables(ForkTextTemplateHelper.Expand(Settings.Destination).Trim());

        switch (Settings.Operation)
        {
            case 0: // 复制
            {
                var target = RequireDestination(destination);
                if (Directory.Exists(source))
                {
                    CopyDirectory(source, target, Settings.Overwrite);
                }
                else if (File.Exists(source))
                {
                    EnsureParentDirectory(target);
                    File.Copy(source, target, Settings.Overwrite);
                }
                else
                {
                    throw new FileNotFoundException($"找不到源文件或目录：{source}");
                }

                break;
            }
            case 1: // 移动
            {
                var target = RequireDestination(destination);
                if (Directory.Exists(source))
                {
                    EnsureParentDirectory(target);
                    if (Directory.Exists(target))
                    {
                        if (!Settings.Overwrite)
                        {
                            throw new IOException($"目标目录已存在：{target}");
                        }

                        Directory.Delete(target, true);
                    }

                    try
                    {
                        Directory.Move(source, target);
                    }
                    catch (IOException)
                    {
                        // 跨卷移动：先复制再删除源。
                        CopyDirectory(source, target, Settings.Overwrite);
                        Directory.Delete(source, true);
                    }
                }
                else if (File.Exists(source))
                {
                    EnsureParentDirectory(target);
                    File.Move(source, target, Settings.Overwrite);
                }
                else
                {
                    throw new FileNotFoundException($"找不到源文件或目录：{source}");
                }

                break;
            }
            case 2: // 删除
            {
                if (Directory.Exists(source))
                {
                    Directory.Delete(source, recursive: true);
                }
                else if (File.Exists(source))
                {
                    File.Delete(source);
                }
                else
                {
                    throw new FileNotFoundException($"找不到要删除的文件或目录：{source}");
                }

                break;
            }
            case 3: // 新建目录
            {
                Directory.CreateDirectory(source);
                break;
            }
            default:
                throw new InvalidOperationException("不支持的文件操作类型。");
        }
    }

    private static string RequireDestination(string destination)
    {
        if (string.IsNullOrWhiteSpace(destination))
        {
            throw new InvalidOperationException("未指定目标路径。");
        }

        return Path.GetFullPath(destination);
    }

    private static void EnsureParentDirectory(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    private static void CopyDirectory(string source, string target, bool overwrite)
    {
        Directory.CreateDirectory(target);
        foreach (var dir in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, dir);
            Directory.CreateDirectory(Path.Combine(target, relative));
        }

        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            var destFile = Path.Combine(target, relative);
            EnsureParentDirectory(destFile);
            File.Copy(file, destFile, overwrite);
        }
    }
}

/// <summary>
/// 「下载文件」行动：把 URL 内容下载到指定文件，自动创建目录。
/// </summary>
[ActionInfo("classisland.fork.downloadFile", "下载文件", "\ue896", addDefaultToMenu: false)]
public class DownloadFileAction : ActionBase<DownloadFileActionSettings>
{
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    });

    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var url = ForkTextTemplateHelper.Expand(Settings.Url).Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new InvalidOperationException("未指定下载地址。");
        }

        var filePath = Environment.ExpandEnvironmentVariables(ForkTextTemplateHelper.Expand(Settings.FilePath).Trim());
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new InvalidOperationException("未指定保存路径。");
        }

        var fullPath = Path.GetFullPath(filePath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(InterruptCancellationToken);
        var timeout = Math.Clamp(Settings.TimeoutSeconds, 1, 3600);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeout));

        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
        response.EnsureSuccessStatusCode();

        var tempPath = fullPath + ".download";
        try
        {
            await using (var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token))
            await using (var file = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await stream.CopyToAsync(file, timeoutCts.Token);
            }

            File.Move(tempPath, fullPath, true);
        }
        catch
        {
            try
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
            catch
            {
                // 清理临时文件失败不影响原始异常。
            }

            throw;
        }
    }
}

/// <summary>
/// 「结束进程」行动：按进程名结束所有匹配的进程。
/// </summary>
[ActionInfo("classisland.fork.killProcess", "结束进程", "\ue71a", addDefaultToMenu: false)]
public class KillProcessAction : ActionBase<KillProcessActionSettings>
{
    private ILogger<KillProcessAction>? Logger => IAppHost.TryGetService<ILogger<KillProcessAction>>();

    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var name = Path.GetFileNameWithoutExtension(
            Environment.ExpandEnvironmentVariables(ForkTextTemplateHelper.Expand(Settings.ProcessName).Trim()));
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("未指定要结束的进程名。");
        }

        var processes = Process.GetProcessesByName(name);
        var count = 0;
        foreach (var process in processes)
        {
            try
            {
                process.Kill(Settings.IncludeChildren);
                count++;
            }
            catch (Exception ex)
            {
                Logger?.LogWarning(ex, "[自动化·结束进程] 结束进程 {Name}（{Pid}）失败。", name, process.Id);
            }
            finally
            {
                process.Dispose();
            }
        }

        Logger?.LogInformation("[自动化·结束进程] 进程 {Name} 共结束 {Count} 个。", name, count);
    }
}

/// <summary>
/// 「自检并自动修复」行动：调用 fork 的自检修复服务，处理缺失目录、损坏配置、原生库依赖等问题。
/// 适合在启动后或异常后作为自动化的一步执行。
/// </summary>
[ActionInfo("classisland.fork.runSelfCheck", "自检并自动修复", "\ue9d9", addDefaultToMenu: false)]
public class RunSelfCheckAction : ActionBase<RunSelfCheckActionSettings>
{
    private ILogger<RunSelfCheckAction>? Logger => IAppHost.TryGetService<ILogger<RunSelfCheckAction>>();

    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var service = IAppHost.TryGetService<FeedbackCollectionService>();
        if (service == null)
        {
            throw new InvalidOperationException("自检服务不可用。");
        }

        var report = await service.RunSelfCheckAsync(InterruptCancellationToken);
        Logger?.LogInformation("[自动化·自检] 发现 {IssueCount} 项问题，已处理 {FixedCount} 项。",
            report.Issues.Count, report.FixedItems.Count);
    }
}

/// <summary>
/// 「锁定屏幕」行动（当前仅支持 Windows）。
/// </summary>
[ActionInfo("classisland.fork.lockScreen", "锁定屏幕", "\ue72e", addDefaultToMenu: false)]
public class LockScreenAction : ActionBase<LockScreenActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("锁定屏幕行动目前仅支持 Windows。");
        }

        if (!LockWorkStation())
        {
            throw new InvalidOperationException("锁定屏幕失败。");
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool LockWorkStation();
}
