using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;

using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;
using ClassIsland.Models.Actions;
using ClassIsland.Services;

using Microsoft.Extensions.Logging;

namespace ClassIsland.Services.Automation.Actions;

/// <summary>
/// 「还原备份」行动：复用官方 Backups/ 目录中的备份包，可选还原最近一次或按名称指定。
/// 还原逻辑对齐官方 RecoverBackupPage.RecoverBackupAsync。
/// </summary>
[ActionInfo("classisland.fork.restoreBackup", "还原备份", "\ue74d", addDefaultToMenu: false)]
public class RestoreBackupAction(ILogger<RestoreBackupAction> logger) : ActionBase<RestoreBackupActionSettings>
{
    protected override async Task OnInvoke()
    {
        var root = CommonDirectories.AppRootFolderPath;
        var backupsDir = Path.Combine(root, "Backups");
        if (!Directory.Exists(backupsDir))
        {
            throw new DirectoryNotFoundException($"找不到备份目录：{backupsDir}");
        }

        string backupPath;
        if (Settings.SelectionMode == 1)
        {
            if (string.IsNullOrWhiteSpace(Settings.BackupName))
            {
                throw new InvalidOperationException("未指定要还原的备份文件名。");
            }
            var name = Path.GetFileName(Settings.BackupName.Trim());
            backupPath = Path.Combine(backupsDir, name);
        }
        else
        {
            var latest = Directory.EnumerateFiles(backupsDir, "*.zip")
                .OrderByDescending(File.GetLastWriteTime)
                .FirstOrDefault();
            if (latest == null)
            {
                throw new FileNotFoundException("Backups 目录下没有可还原的备份包。", backupsDir);
            }
            backupPath = latest;
        }

        if (!File.Exists(backupPath))
        {
            throw new FileNotFoundException($"找不到备份文件：{backupPath}");
        }

        logger.LogInformation("[自动化·还原备份] 正在还原 {Backup}", backupPath);

        if (Settings.CleanBeforeRestore)
        {
            TryDeleteFile(Path.Combine(root, "Settings.json"));
            TryDeleteFile(Path.Combine(root, "Settings.json.bak"));
            TryDeleteDirectory(CommonDirectories.AppConfigPath);
            TryDeleteDirectory(Path.Combine(root, "Profiles"));
        }

        await Task.Run(() =>
        {
            ZipFile.ExtractToDirectory(backupPath, root, overwriteFiles: true);
        });

        logger.LogInformation("[自动化·还原备份] 已还原 {Backup}", backupPath);

        if (Settings.RestartAfterRestore)
        {
            await Task.Delay(300);
            AppBase.Current.Restart(quiet: true);
        }
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"删除 {path} 失败：{ex.Message}"); }
    }

    private static void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, true); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"删除目录 {path} 失败：{ex.Message}"); }
    }
}

/// <summary>
/// 「创建备份」行动：直接调用官方 FileFolderService.CreateBackupAsync。
/// 与「设置变动时」触发器组合，可在配置变化时自动留底。
/// </summary>
[ActionInfo("classisland.fork.createBackup", "创建备份", "\ue74e", addDefaultToMenu: false)]
public class CreateBackupAction : ActionBase<CreateBackupActionSettings>
{
    protected override async Task OnInvoke()
    {
        var prefix = Settings.FileNamePrefix?.Trim();
        var filename = string.IsNullOrWhiteSpace(prefix) ? null : prefix;
        await FileFolderService.CreateBackupAsync(Settings.IsAutoBackup, filename);
    }
}
