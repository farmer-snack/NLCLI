using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using ClassIsland.Core;
using ClassIsland.Shared;

using Microsoft.Extensions.Logging;

namespace ClassIsland.Services;

/// <summary>
/// 配置快照备份与还原服务（fork 定制）。
/// 把 Settings.json、Config（排除快照目录自身）、Profiles、Management 与插件的启用/卸载标记
/// 打包成一个带时间戳的 zip 快照；还原前自动为当前配置留一份备份，还原成功后重启应用，
/// 避免内存中的旧配置被防抖保存写回磁盘、覆盖刚还原的内容。
/// </summary>
public sealed class ConfigSnapshotService
{
    private const string SnapshotFolderName = "ConfigSnapshots";
    private const string DataPrefix = "data/";
    private const string InfoEntryName = "snapshot-info.txt";
    private const int MaxAutoBackups = 20;

    private readonly ILogger<ConfigSnapshotService> _logger;
    private readonly object _gate = new();

    public ConfigSnapshotService(ILogger<ConfigSnapshotService> logger)
    {
        _logger = logger;
    }

    public bool IsBusy { get; private set; }

    public string Status { get; private set; } = "尚未开始。";

    public event EventHandler? StateChanged;

    /// <summary>快照存放目录：Config/ConfigSnapshots。</summary>
    public static string SnapshotDirectory => Path.Combine(CommonDirectories.AppConfigPath, SnapshotFolderName);

    private void Report(string status)
    {
        Status = status;
        _logger.LogInformation("[配置快照] {Status}", status);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>列出全部快照，按时间倒序。</summary>
    public IReadOnlyList<SnapshotInfo> GetSnapshots()
    {
        if (!Directory.Exists(SnapshotDirectory))
        {
            return Array.Empty<SnapshotInfo>();
        }
        var list = new List<SnapshotInfo>();
        foreach (var file in Directory.EnumerateFiles(SnapshotDirectory, "*.zip", SearchOption.TopDirectoryOnly))
        {
            var info = ReadSnapshotInfo(file);
            if (info != null)
            {
                list.Add(info);
            }
        }
        return list.OrderByDescending(x => x.CreatedAt).ToList();
    }

    /// <summary>创建一份配置快照，返回快照信息。</summary>
    public Task<SnapshotInfo> CreateSnapshotAsync(string note, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (IsBusy) throw new InvalidOperationException("已有快照操作正在进行。");
            IsBusy = true;
        }

        return Task.Run(() =>
        {
            try
            {
                Report("正在创建配置快照…");
                Directory.CreateDirectory(SnapshotDirectory);
                var fileName = MakeSnapshotFileName();
                var path = Path.Combine(SnapshotDirectory, fileName);
                var createdAt = DateTimeOffset.Now;
                var files = CollectConfigFiles();

                var tmp = path + ".tmp";
                try
                {
                    using (var archive = ZipFile.Open(tmp, ZipArchiveMode.Create))
                    {
                        foreach (var (fullPath, relativePath) in files)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            try
                            {
                                archive.CreateEntryFromFile(fullPath, DataPrefix + relativePath,
                                    CompressionLevel.Optimal);
                            }
                            catch (Exception ex)
                            {
                                // 单个文件被占用时跳过，不放弃整份快照。
                                _logger.LogWarning(ex, "快照跳过被占用文件：{Path}", fullPath);
                            }
                        }
                        AddInfoEntry(archive, createdAt, note, files.Count);
                    }
                    File.Move(tmp, path, true);
                }
                finally
                {
                    if (File.Exists(tmp)) File.Delete(tmp);
                }

                var info = new SnapshotInfo(fileName, path, createdAt, new FileInfo(path).Length, note ?? "",
                    files.Count, IsAutoBackup: false);
                Report($"快照已创建：{fileName}（{files.Count} 个文件）");
                return info;
            }
            finally
            {
                IsBusy = false;
            }
        }, cancellationToken);
    }

    /// <summary>
    /// 还原指定快照。还原前会自动留一份当前配置备份；成功后重启应用以加载配置。
    /// </summary>
    public Task RestoreSnapshotAsync(string fileName, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (IsBusy) throw new InvalidOperationException("已有快照操作正在进行。");
            IsBusy = true;
        }

        return Task.Run(() =>
        {
            try
            {
                var path = Path.Combine(SnapshotDirectory, Path.GetFileName(fileName));
                if (!File.Exists(path))
                {
                    throw new FileNotFoundException("找不到指定的快照文件。", path);
                }

                Report("正在校验快照完整性…");
                var entries = ValidateAndReadEntries(path, out var tempRoot, cancellationToken);

                try
                {
                    // 还原前先自动备份当前配置，避免还原错版本后无法回退。
                    Report("正在为当前配置创建还原前备份…");
                    var backup = CreateAutoBackupAsync(cancellationToken).GetAwaiter().GetResult();

                    Report("正在还原配置文件…");
                    var root = Path.GetFullPath(CommonDirectories.AppRootFolderPath);
                    var restored = 0;
                    var failed = new List<string>();
                    foreach (var (relativePath, tempFile) in entries)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var target = Path.GetFullPath(Path.Combine(root, relativePath));
                        // 安全校验：目标必须落在应用根目录内，防止恶意 zip 路径穿越。
                        if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                        {
                            continue;
                        }
                        try
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                            var tmp = target + ".snapshot-tmp";
                            File.Copy(tempFile, tmp, true);
                            File.Move(tmp, target, true);
                            restored++;
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "还原文件失败：{Path}", target);
                            failed.Add(relativePath);
                        }
                    }

                    Report(restored > 0
                        ? $"已还原 {restored} 个文件" + (failed.Count > 0 ? $"（{failed.Count} 个失败）" : "") +
                          $"，还原前备份：{backup.FileName}。即将重启应用以加载配置…"
                        : $"没有文件被还原（{failed.Count} 个失败），已保留还原前备份：{backup.FileName}。");

                    // 关键：必须重启。否则 SettingsService 等内存对象仍是旧值，
                    // 400ms 防抖保存一旦触发就会把旧配置写回磁盘，覆盖刚还原的文件。
                    if (restored > 0)
                    {
                        Thread.Sleep(300);
                        AppBase.Current.Restart(quiet: true);
                    }
                }
                finally
                {
                    try { Directory.Delete(tempRoot, true); } catch { }
                }
            }
            finally
            {
                IsBusy = false;
            }
        }, cancellationToken);
    }

    private async Task<SnapshotInfo> CreateAutoBackupAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(SnapshotDirectory);
        var fileName = MakeSnapshotFileName("auto");
        var path = Path.Combine(SnapshotDirectory, fileName);
        var createdAt = DateTimeOffset.Now;
        var files = CollectConfigFiles();
        var tmp = path + ".tmp";
        try
        {
            using (var archive = ZipFile.Open(tmp, ZipArchiveMode.Create))
            {
                foreach (var (fullPath, relativePath) in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        archive.CreateEntryFromFile(fullPath, DataPrefix + relativePath, CompressionLevel.Fastest);
                    }
                    catch
                    {
                        // 忽略单个占用文件。
                    }
                }
                AddInfoEntry(archive, createdAt, "还原前自动备份", files.Count);
            }
            File.Move(tmp, path, true);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }

        TrimAutoBackups();
        return new SnapshotInfo(fileName, path, createdAt, new FileInfo(path).Length, "还原前自动备份",
            files.Count, IsAutoBackup: true);
    }

    /// <summary>删除一个快照文件。</summary>
    public void DeleteSnapshot(string fileName)
    {
        var safe = Path.GetFileName(fileName);
        var path = Path.Combine(SnapshotDirectory, safe);
        try
        {
            if (File.Exists(path)) File.Delete(path);
            Report($"已删除快照：{safe}");
        }
        catch (Exception ex)
        {
            Report($"删除快照失败：{ex.Message}");
        }
    }

    /// <summary>打开快照目录。</summary>
    public void OpenSnapshotDirectory()
    {
        Directory.CreateDirectory(SnapshotDirectory);
        try
        {
            if (OperatingSystem.IsWindows())
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(SnapshotDirectory)
                    { UseShellExecute = true });
            }
            else if (OperatingSystem.IsMacOS())
            {
                System.Diagnostics.Process.Start("open", SnapshotDirectory);
            }
            else
            {
                System.Diagnostics.Process.Start("xdg-open", SnapshotDirectory);
            }
        }
        catch
        {
            // 打不开文件管理器时忽略，路径会显示在状态里。
        }
    }

    /// <summary>
    /// 收集需要纳入快照的配置文件，返回 (绝对路径, 相对 AppRootFolderPath 的路径)。
    /// 快照目录自身位于 Config 之下，必须显式排除，否则会递归把历史快照越打包越大。
    /// </summary>
    private static List<(string FullPath, string RelativePath)> CollectConfigFiles()
    {
        var root = Path.GetFullPath(CommonDirectories.AppRootFolderPath);
        var result = new List<(string, string)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddFile(string fullPath)
        {
            if (!File.Exists(fullPath)) return;
            var full = Path.GetFullPath(fullPath);
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return;
            var relative = Path.GetRelativePath(root, full).Replace('\\', '/');
            if (seen.Add(relative))
            {
                result.Add((full, relative));
            }
        }

        void AddDirectory(string dir, string? excludeExact = null)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                var full = Path.GetFullPath(file);
                if (excludeExact != null &&
                    full.StartsWith(excludeExact + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                AddFile(full);
            }
        }

        AddFile(Path.Combine(root, "Settings.json"));
        AddDirectory(CommonDirectories.AppConfigPath, Path.GetFullPath(SnapshotDirectory));
        AddDirectory(ProfileService.ProfilePath);
        AddDirectory(Management.ManagementService.ManagementConfigureFolderPath);

        // 插件启用/卸载状态以 .disabled / .uninstall 标记文件形式存在。
        var pluginsRoot = Path.Combine(root, "Plugins");
        if (Directory.Exists(pluginsRoot))
        {
            foreach (var file in Directory.EnumerateFiles(pluginsRoot, ".*", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(file);
                if (name is ".disabled" or ".uninstall")
                {
                    AddFile(file);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// 校验快照 zip 可正常读取，并把 data/ 下的条目解压到临时目录返回。
    /// 任一条目损坏则整体失败，不改动任何现有配置。
    /// </summary>
    private static List<(string RelativePath, string TempFile)> ValidateAndReadEntries(string zipPath,
        out string tempRoot, CancellationToken cancellationToken)
    {
        tempRoot = Path.Combine(CommonDirectories.AppTempFolderPath, "SnapshotRestore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var entries = new List<(string, string)>();
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in archive.Entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (entry.FullName.EndsWith('/')) continue;
                    if (!entry.FullName.StartsWith(DataPrefix, StringComparison.Ordinal)) continue;
                    var relative = entry.FullName[DataPrefix.Length..].Replace('/', Path.DirectorySeparatorChar);
                    if (string.IsNullOrWhiteSpace(relative) || relative.Contains("..")) continue;
                    var dest = Path.GetFullPath(Path.Combine(tempRoot, relative));
                    if (!dest.StartsWith(tempRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    entry.ExtractToFile(dest, true);
                    entries.Add((relative, dest));
                }
            }
            if (entries.Count == 0)
            {
                throw new InvalidDataException("快照中没有可还原的配置文件（可能已损坏）。");
            }
            return entries;
        }
        catch
        {
            try { Directory.Delete(tempRoot, true); } catch { }
            throw;
        }
    }

    private static SnapshotInfo? ReadSnapshotInfo(string zipPath)
    {
        try
        {
            using var archive = ZipFile.OpenRead(zipPath);
            var info = archive.GetEntry(InfoEntryName);
            string note = "";
            DateTimeOffset created = File.GetLastWriteTime(zipPath);
            int fileCount = 0;
            if (info != null)
            {
                using var reader = new StreamReader(info.Open(), Encoding.UTF8);
                var text = reader.ReadToEnd();
                foreach (var line in text.Split('\n'))
                {
                    if (line.StartsWith("note=", StringComparison.Ordinal)) note = line["note=".Length..].TrimEnd('\r');
                    else if (line.StartsWith("time=", StringComparison.Ordinal) &&
                             DateTimeOffset.TryParse(line["time=".Length..].TrimEnd('\r'), out var t)) created = t;
                    else if (line.StartsWith("files=", StringComparison.Ordinal) &&
                             int.TryParse(line["files=".Length..].TrimEnd('\r'), out var c)) fileCount = c;
                }
            }
            var fileName = Path.GetFileName(zipPath);
            return new SnapshotInfo(fileName, zipPath, created, new FileInfo(zipPath).Length, note, fileCount,
                fileName.Contains("-auto", StringComparison.Ordinal));
        }
        catch
        {
            return null;
        }
    }

    private static void AddInfoEntry(ZipArchive archive, DateTimeOffset createdAt, string note, int fileCount)
    {
        var entry = archive.CreateEntry(InfoEntryName);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.WriteLine($"time={createdAt:o}");
        writer.WriteLine($"note={(note ?? "").Replace('\n', ' ').Replace('\r', ' ')}");
        writer.WriteLine($"files={fileCount}");
    }

    private static string MakeSnapshotFileName(string suffix = "")
    {
        var baseName = $"snapshot-{DateTime.Now:yyyyMMdd-HHmmss}{suffix}";
        var path = Path.Combine(SnapshotDirectory, baseName + ".zip");
        if (!File.Exists(path)) return baseName + ".zip";
        for (var i = 1; i < 1000; i++)
        {
            var candidate = $"{baseName}-{i}.zip";
            if (!File.Exists(Path.Combine(SnapshotDirectory, candidate))) return candidate;
        }
        return $"{baseName}-{Guid.NewGuid():N}.zip";
    }

    private static void TrimAutoBackups()
    {
        try
        {
            var autos = Directory.EnumerateFiles(SnapshotDirectory, "snapshot-*auto*.zip", SearchOption.TopDirectoryOnly)
                .OrderByDescending(File.GetCreationTimeUtc)
                .Skip(MaxAutoBackups)
                .ToList();
            foreach (var file in autos)
            {
                try { File.Delete(file); } catch { }
            }
        }
        catch
        {
            // 清理旧备份失败不影响主流程。
        }
    }

    public sealed record SnapshotInfo(string FileName, string FullPath, DateTimeOffset CreatedAt,
        long SizeBytes, string Note, int FileCount, bool IsAutoBackup)
    {
        public string DisplayName =>
            $"{CreatedAt:yyyy-MM-dd HH:mm:ss}" + (IsAutoBackup ? "（还原前自动备份）" : "") +
            (string.IsNullOrWhiteSpace(Note) ? "" : $" · {Note}");

        public string SummaryText => $"{FileCount} 个文件 · {SizeBytes / 1024.0:N1} KB";
    }
}
