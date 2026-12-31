using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;
using ClassIsland.Models.Actions;

namespace ClassIsland.Services.Automation.Actions;

/// <summary>
/// 「写入文件」行动：把文本写入指定文件（覆盖或追加），自动创建不存在的目录。
/// 路径与内容支持占位符：{time} {date} {datetime} {user} {machine} {{配置变量名}}。
/// </summary>
[ActionInfo("classisland.fork.writeFile", "写入文件", "\ue7c3", addDefaultToMenu: false)]
public class WriteFileAction : ActionBase<WriteFileActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var path = ForkTextTemplateHelper.Expand(Settings.Path).Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("未指定要写入的文件路径。");
        }

        path = Environment.ExpandEnvironmentVariables(path);
        var fullPath = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var content = ForkTextTemplateHelper.Expand(Settings.Content);
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        if (Settings.Append)
        {
            await File.AppendAllTextAsync(fullPath, content, encoding);
        }
        else
        {
            await File.WriteAllTextAsync(fullPath, content, encoding);
        }
    }
}

/// <summary>
/// 「等待直到条件满足」行动：轮询指定条件，满足后继续；可配置轮询间隔与超时。
/// 这是对官方「等待时长」的补充——不用猜多久，条件达成即继续。
/// </summary>
[ActionInfo("classisland.fork.waitUntil", "等待直到条件满足", "\ue9a8", addDefaultToMenu: false)]
public class WaitUntilAction : ActionBase<WaitUntilActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        if (Settings.Condition is 0 or 1 && string.IsNullOrWhiteSpace(Settings.Path))
        {
            throw new InvalidOperationException("未指定要检查的文件路径。");
        }

        if (Settings.Condition is 2 or 3 && string.IsNullOrWhiteSpace(Settings.ProcessName))
        {
            throw new InvalidOperationException("未指定要检查的进程名。");
        }

        var poll = Math.Max(50, Settings.PollMilliseconds);
        var timeout = Settings.TimeoutSeconds;
        var startedAt = Environment.TickCount64;

        try
        {
            while (!InterruptCancellationToken.IsCancellationRequested)
            {
                if (IsConditionSatisfied())
                {
                    return;
                }

                if (timeout > 0 && Environment.TickCount64 - startedAt >= timeout * 1000L)
                {
                    throw new TimeoutException($"等待条件满足超时（{timeout} 秒）。");
                }

                await Task.Delay(poll, InterruptCancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // 行动被中断（用户停止、切换配置等），按中断语义正常结束。
        }
    }

    private bool IsConditionSatisfied()
    {
        switch (Settings.Condition)
        {
            case 0:
                return File.Exists(Environment.ExpandEnvironmentVariables(ForkTextTemplateHelper.Expand(Settings.Path).Trim()));
            case 1:
                return !File.Exists(Environment.ExpandEnvironmentVariables(ForkTextTemplateHelper.Expand(Settings.Path).Trim()));
            case 2:
            case 3:
                var name = Path.GetFileNameWithoutExtension(Settings.ProcessName.Trim());
                if (string.IsNullOrWhiteSpace(name))
                {
                    return false;
                }

                var running = false;
                try
                {
                    var processes = System.Diagnostics.Process.GetProcessesByName(name);
                    running = processes.Length > 0;
                    foreach (var process in processes)
                    {
                        process.Dispose();
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    running = false;
                }

                return Settings.Condition == 2 ? running : !running;
            case 4:
                return System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable();
            case 5:
                return !System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable();
            default:
                return true;
        }
    }
}
