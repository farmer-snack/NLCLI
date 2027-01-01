using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Threading;

using ClassIsland.Core;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Platforms.Abstraction.Enums;
using ClassIsland.Shared;
using ClassIsland.Shared.Helpers;
using ClassIsland.Models;
using ClassIsland.Services.PluginCompatibility;

using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace ClassIsland.Services;

/// <summary>
/// 「问题反馈收集」与「自检并修复」服务（fork 定制）。
/// 反馈收集是一个跨两次重启的向导状态机：每一步完成后把阶段和用户诉求落盘到
/// Config/FeedbackSession.json，需要重启的应用阶段在重启前先写好下一阶段，
/// 应用下次启动完成时由 <see cref="ResumePendingSessionAsync"/> 自动续跑。
/// </summary>
public sealed class FeedbackCollectionService
{
    /// <summary>Filebin 上固定的 bin 名称。</summary>
    public const string FilebinName = "classisland-feedback";

    /// <summary>引导用户提交更多信息的站点。</summary>
    public const string MoreInfoUrl = "https://farmer-snack.github.io";

    private const string SessionFileName = "FeedbackSession.json";
    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    private readonly SettingsService _settingsService;
    private readonly NativeDependencyService _nativeDependencyService;
    private readonly ILogger<FeedbackCollectionService> _logger;
    private readonly object _gate = new();
    private CancellationTokenSource? _runningCancellation;
    private bool _isRunning;

    public FeedbackCollectionService(SettingsService settingsService,
        NativeDependencyService nativeDependencyService,
        ILogger<FeedbackCollectionService> logger)
    {
        _settingsService = settingsService;
        _nativeDependencyService = nativeDependencyService;
        _logger = logger;
    }

    public bool IsRunning => _isRunning;

    public string Status { get; private set; } = "尚未开始。";

    public event EventHandler? StateChanged;

    private static string SessionPath => Path.Combine(CommonDirectories.AppConfigPath, SessionFileName);

    private static string ScreenshotDirectory => Path.Combine(CommonDirectories.AppCacheFolderPath, "FeedbackScreenshots");

    /// <summary>
    /// 当前是否存在需要重启后续跑的未完成会话。
    /// </summary>
    public bool HasPendingSession
    {
        get
        {
            var session = TryLoadSession();
            return session != null && IsPendingStage(session.Stage);
        }
    }

    /// <summary>最近一次完成的反馈结果（含压缩包路径、上传链接与引导地址）。</summary>
    public FeedbackResult? LastResult { get; private set; }

    private static bool IsPendingStage(FeedbackStage stage) =>
        stage is FeedbackStage.AfterEnablePluginsCapture or FeedbackStage.AfterDisablePluginsCapture;

    private void Report(string status)
    {
        Status = status;
        _logger.LogInformation("[反馈收集] {Status}", status);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 用户点击「开始收集反馈」的入口。
    /// </summary>
    public async Task StartAsync(string userNote, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_isRunning)
            {
                return;
            }
            _isRunning = true;
            _runningCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        }

        try
        {
            // fork：反馈收集前先清理上次残留的会话，再跑一次自检，优先自动修复可修复的问题，
            // 并把自检结果写进反馈包。
            await CleanupResidualSessionAsync(null, null);
            Report("正在先检查可自动修复的问题…");
            SelfCheckReport? selfCheck = null;
            try
            {
                selfCheck = await RunSelfCheckAsync(_runningCancellation.Token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "反馈前的自动自检失败，将继续收集反馈。");
            }

            var session = new FeedbackSession
            {
                Id = DateTime.Now.ToString("yyyyMMdd-HHmmss"),
                Stage = FeedbackStage.PrepareAndBaseline,
                UserNote = userNote ?? "",
                CreatedAt = DateTimeOffset.Now.ToString("o"),
                SelfCheckSummary = selfCheck == null ? "" : BuildSelfCheckSummary(selfCheck)
            };
            SaveSession(session);
            if (selfCheck != null && selfCheck.FixedItems.Count > 0)
            {
                Report($"已自动处理 {selfCheck.FixedItems.Count} 项自检问题，开始收集反馈…");
            }
            else
            {
                Report("自检完成，开始收集反馈…");
            }

            await ExecuteFromStageAsync(session, _runningCancellation.Token);
        }
        catch (OperationCanceledException)
        {
            Report("已取消反馈收集，正在恢复原有设置…");
            await RestoreSessionAsync(TryLoadSession());
            ClearSession();
            Report("已取消。");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "反馈收集失败。");
            var session = TryLoadSession();
            if (session != null)
            {
                session.LastError = ex.Message;
                SaveSession(session);
            }
            Report($"反馈收集失败：{ex.Message}");
            await RestoreSessionAsync(session);
        }
        finally
        {
            lock (_gate)
            {
                _isRunning = false;
                _runningCancellation?.Dispose();
                _runningCancellation = null;
            }
        }
    }

    /// <summary>
    /// 应用启动完成时调用：若上次反馈流程停在重启等待阶段，自动续跑。
    /// </summary>
    public async Task ResumePendingSessionAsync()
    {
        var session = TryLoadSession();
        if (session == null || !IsPendingStage(session.Stage))
        {
            return;
        }

        lock (_gate)
        {
            if (_isRunning)
            {
                return;
            }
            _isRunning = true;
            _runningCancellation = new CancellationTokenSource();
        }

        try
        {
            Report("正在继续反馈收集…");
            await ExecuteFromStageAsync(session, _runningCancellation.Token);
        }
        catch (OperationCanceledException)
        {
            Report("已取消反馈收集，正在恢复原有设置…");
            await RestoreSessionAsync(session);
            ClearSession();
            Report("已取消。");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "反馈收集重启续跑失败。");
            session.LastError = ex.Message;
            SaveSession(session);
            Report($"反馈收集续跑失败：{ex.Message}");
            await RestoreSessionAsync(session);
        }
        finally
        {
            lock (_gate)
            {
                _isRunning = false;
                _runningCancellation?.Dispose();
                _runningCancellation = null;
            }
        }
    }

    /// <summary>
    /// 取消正在进行的反馈收集并恢复原始设置。
    /// </summary>
    public void Cancel()
    {
        try
        {
            _runningCancellation?.Cancel();
        }
        catch
        {
            // 忽略释放竞态。
        }
    }

    /// <summary>
    /// 清理残留会话并恢复原始设置（供用户手动重试或放弃时使用）。
    /// </summary>
    public async Task ResetAsync()
    {
        var session = TryLoadSession();
        await RestoreSessionAsync(session);
        ClearSession();
        LastResult = null;
        Report("已清理反馈会话并恢复原有设置。");
    }

    private async Task ExecuteFromStageAsync(FeedbackSession session, CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (session.Stage)
            {
                case FeedbackStage.PrepareAndBaseline:
                    await PrepareAndBaselineAsync(session, cancellationToken);
                    break;
                case FeedbackStage.ShowAllAndCapture:
                    await ShowAllAndCaptureAsync(session, cancellationToken);
                    break;
                case FeedbackStage.EnablePluginsAndRestart:
                    EnablePluginsAndRestart(session);
                    return;
                case FeedbackStage.AfterEnablePluginsCapture:
                    await AfterEnablePluginsCaptureAsync(session, cancellationToken);
                    break;
                case FeedbackStage.DisablePluginsAndRestart:
                    DisablePluginsAndRestart(session);
                    return;
                case FeedbackStage.AfterDisablePluginsCapture:
                    await AfterDisablePluginsCaptureAsync(session, cancellationToken);
                    break;
                case FeedbackStage.PackageAndUpload:
                    await PackageAndUploadAsync(session, cancellationToken);
                    return;
                default:
                    return;
            }
        }
    }

    /// <summary>
    /// 阶段 1：最小化前台所有窗口，截图；若开启「禁止截屏」，临时关掉后再截一张。
    /// </summary>
    private async Task PrepareAndBaselineAsync(FeedbackSession session, CancellationToken cancellationToken)
    {
        Report("正在记录当前设置并最小化前台窗口…");
        if (!session.OriginalCaptured)
        {
            var settings = _settingsService.Settings;
            session.OriginalCaptureBlocking = settings.IsWindowCaptureBlockingEnabled;
            session.OriginalScreenRecordingMode = settings.IsScreenRecordingModeEnabled;
            session.OriginalHideOnClass = settings.HideOnClass;
            session.OriginalHideOnFullscreen = settings.HideOnFullscreen;
            session.OriginalHideOnMaxWindow = settings.HideOnMaxWindow;
            session.OriginalPluginDisabled = CaptureOriginalPluginDisabledState();
            session.OriginalCaptured = true;
            SaveSession(session);
        }

        nint mainWindowHandle = IntPtr.Zero;
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            mainWindowHandle = IAppHost.TryGetService<MainWindow>()?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        });
        MinimizeForegroundWindows(mainWindowHandle);
        await WaitForUiAsync(600, cancellationToken);
        await CaptureAsync(session, "01-minimized.png", "已最小化前台窗口，正在截图（1/5）…", cancellationToken);

        if (session.OriginalCaptureBlocking || session.OriginalScreenRecordingMode)
        {
            await Dispatcher.UIThread.InvokeAsync(ApplyCaptureUnblockedWindowFeatures);
            await WaitForUiAsync(500, cancellationToken);
            await CaptureAsync(session, "02-capture-unblocked.png",
                "已临时关闭「禁止截屏 / 屏幕录制模式」，正在截图（2/5）…", cancellationToken);
        }

        session.Stage = FeedbackStage.ShowAllAndCapture;
        SaveSession(session);
    }

    /// <summary>
    /// 阶段 2：把所有行、所有组件都显示出来再截一张，随后恢复显示相关设置。
    /// </summary>
    private async Task ShowAllAndCaptureAsync(FeedbackSession session, CancellationToken cancellationToken)
    {
        Report("正在显示所有行与所有组件…");
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var settings = _settingsService.Settings;
            settings.HideOnClass = false;
            settings.HideOnFullscreen = false;
            settings.HideOnMaxWindow = false;
            ApplyCaptureUnblockedWindowFeatures();
            if (IAppHost.GetService<MainWindow>() is { ViewModel: { } vm })
            {
                vm.IsEditMode = true;
            }
        });
        await WaitForUiAsync(700, cancellationToken);
        await CaptureAsync(session, "03-all-components.png", "已显示所有行与组件，正在截图（3/5）…", cancellationToken);

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            var settings = _settingsService.Settings;
            settings.HideOnClass = session.OriginalHideOnClass;
            settings.HideOnFullscreen = session.OriginalHideOnFullscreen;
            settings.HideOnMaxWindow = session.OriginalHideOnMaxWindow;
            if (IAppHost.GetService<MainWindow>() is { ViewModel: { } vm })
            {
                vm.IsEditMode = false;
                if (IAppHost.TryGetService<MainWindow>() is { } mainWindow)
                {
                    // 退出编辑模式后恢复工具窗口标记，避免窗口长期停留在非工具窗口样式。
                    PlatformServices.WindowPlatformService.SetWindowFeature(mainWindow, WindowFeatures.ToolWindow,
                        !settings.IsScreenRecordingModeEnabled);
                }
            }
        });

        session.Stage = FeedbackStage.EnablePluginsAndRestart;
        SaveSession(session);
    }

    /// <summary>阶段 3：打开所有插件并重启。</summary>
    private void EnablePluginsAndRestart(FeedbackSession session)
    {
        Report("正在启用全部插件并重启应用…");
        SetAllPluginsEnabled(true);
        session.Stage = FeedbackStage.AfterEnablePluginsCapture;
        SaveSession(session);
        RestartApp();
    }

    /// <summary>阶段 4（重启后）：全插件状态下的截图，然后关闭全部插件并重启。</summary>
    private async Task AfterEnablePluginsCaptureAsync(FeedbackSession session, CancellationToken cancellationToken)
    {
        await WaitForUiAsync(1500, cancellationToken);
        await CaptureAsync(session, "04-all-plugins.png", "已启用全部插件，正在截图（4/5）…", cancellationToken);
        session.Stage = FeedbackStage.DisablePluginsAndRestart;
        SaveSession(session);
    }

    /// <summary>阶段 5：关闭所有插件并重启。</summary>
    private void DisablePluginsAndRestart(FeedbackSession session)
    {
        Report("正在禁用全部插件并重启应用…");
        SetAllPluginsEnabled(false);
        session.Stage = FeedbackStage.AfterDisablePluginsCapture;
        SaveSession(session);
        RestartApp();
    }

    /// <summary>阶段 6（重启后）：无插件状态下的截图，然后恢复原始设置并打包上传。</summary>
    private async Task AfterDisablePluginsCaptureAsync(FeedbackSession session, CancellationToken cancellationToken)
    {
        await WaitForUiAsync(1500, cancellationToken);
        await CaptureAsync(session, "05-no-plugins.png", "已禁用全部插件，正在截图（5/5）…", cancellationToken);
        await RestoreSessionAsync(session);
        session.Stage = FeedbackStage.PackageAndUpload;
        SaveSession(session);
    }

    /// <summary>阶段 7：打包截图、设置与插件清单成时间戳 zip，上传 Filebin 并给出引导。</summary>
    private async Task PackageAndUploadAsync(FeedbackSession session, CancellationToken cancellationToken)
    {
        var zipName = $"{DateTime.Now:yyyyMMdd-HHmmss}.zip";
        var zipPath = Path.Combine(ScreenshotDirectory, zipName);
        Report("正在打包反馈信息…");

        await Task.Run(() =>
        {
            Directory.CreateDirectory(ScreenshotDirectory);
            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }
            using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);
            foreach (var shot in session.Screenshots)
            {
                var full = Path.Combine(ScreenshotDirectory, shot);
                if (File.Exists(full))
                {
                    archive.CreateEntryFromFile(full, $"screenshots/{shot}");
                }
            }

            AddTextEntry(archive, "feedback.txt",
                "诉求：\n" + (string.IsNullOrWhiteSpace(session.UserNote) ? "（未填写）" : session.UserNote) +
                "\n\n收集时间：" + session.CreatedAt +
                "\n反馈会话：" + session.Id +
                "\n引导提交更多信息：" + MoreInfoUrl +
                "\n\n自动自检结果：\n" +
                (string.IsNullOrWhiteSpace(session.SelfCheckSummary) ? "（未执行）" : session.SelfCheckSummary) +
                "\n");
            if (!string.IsNullOrWhiteSpace(session.SelfCheckSummary))
            {
                AddTextEntry(archive, "selfcheck.txt", session.SelfCheckSummary);
            }

            AddDirectoryFiles(archive, CommonDirectories.AppConfigPath, "config", "*.json");
            var settingsFile = Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json");
            if (File.Exists(settingsFile))
            {
                archive.CreateEntryFromFile(settingsFile, "config/Settings.json");
            }

            AddTextEntry(archive, "plugins.txt", BuildPluginManifestReport());
        }, cancellationToken);

        string? uploadUrl = null;
        string? uploadError = null;
        try
        {
            Report("正在上传反馈包到 Filebin…");
            uploadUrl = await UploadToFilebinAsync(zipPath, zipName, cancellationToken);
        }
        catch (Exception ex)
        {
            uploadError = ex.Message;
            _logger.LogWarning(ex, "反馈包上传 Filebin 失败，压缩包已保留在本地：{ZipPath}", zipPath);
        }

        var result = new FeedbackResult(zipPath, uploadUrl, uploadError, MoreInfoUrl);
        LastResult = result;
        session.Stage = FeedbackStage.Completed;
        session.LastZipPath = zipPath;
        session.LastUploadUrl = uploadUrl;
        session.LastError = uploadError;
        SaveSession(session);

        Report(uploadUrl == null
            ? $"上传失败（{uploadError}），压缩包已保留在本地：{zipPath}。请前往 {MoreInfoUrl} 提交更多信息。"
            : $"收集完成，请前往 {MoreInfoUrl} 提交更多信息并附上：{uploadUrl}");
    }

    /// <summary>
    /// 自检并修复常见问题（fork 定制）：配置目录、损坏的设置文件、原生库依赖、残留插件标记。
    /// </summary>
    public async Task<SelfCheckReport> RunSelfCheckAsync(CancellationToken cancellationToken)
    {
        var issues = new List<string>();
        var fixedItems = new List<string>();

        foreach (var dir in new[]
                 {
                     CommonDirectories.AppConfigPath,
                     CommonDirectories.AppCacheFolderPath,
                     CommonDirectories.AppTempFolderPath,
                     CommonDirectories.AppLogFolderPath,
                     Path.Combine(CommonDirectories.AppRootFolderPath, "Plugins")
                 })
        {
            try
            {
                if (!Directory.Exists(dir))
                {
                    issues.Add($"目录缺失：{dir}");
                    Directory.CreateDirectory(dir);
                    fixedItems.Add($"已创建目录：{dir}");
                }
            }
            catch (Exception ex)
            {
                issues.Add($"无法创建目录 {dir}：{ex.Message}");
            }
        }

        // 设置文件缺失但存在备份时直接恢复。
        try
        {
            var missingSettingsPath = Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json");
            var missingSettingsBackup = missingSettingsPath + ".bak";
            if (!File.Exists(missingSettingsPath) && File.Exists(missingSettingsBackup))
            {
                issues.Add("Settings.json 缺失，但存在 Settings.json.bak。");
                File.Copy(missingSettingsBackup, missingSettingsPath, true);
                fixedItems.Add("已从 Settings.json.bak 恢复 Settings.json。");
            }
        }
        catch (Exception ex)
        {
            issues.Add($"恢复缺失的 Settings.json 失败：{ex.Message}");
        }

        // 配置目录内损坏的 JSON 文件有 .bak 备份时自动恢复。
        try
        {
            if (Directory.Exists(CommonDirectories.AppConfigPath))
            {
                foreach (var configFile in Directory.EnumerateFiles(CommonDirectories.AppConfigPath, "*.json",
                             SearchOption.TopDirectoryOnly))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var configName = Path.GetFileName(configFile);
                    if (string.Equals(configName, SessionFileName, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var backupFile = configFile + ".bak";
                    if (!File.Exists(backupFile))
                    {
                        continue;
                    }

                    try
                    {
                        using var _ = JsonDocument.Parse(File.ReadAllText(configFile));
                    }
                    catch (JsonException)
                    {
                        issues.Add($"配置文件损坏：{configName}");
                        File.Copy(backupFile, configFile, true);
                        fixedItems.Add($"已从 {configName}.bak 恢复 {configName}。");
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            issues.Add($"检查配置目录失败：{ex.Message}");
        }

        // 清理临时目录中超过 7 天的残留文件。
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Directory.Exists(CommonDirectories.AppTempFolderPath))
            {
                var cutoff = DateTime.Now.AddDays(-7);
                var removed = 0;
                foreach (var tempFile in Directory.EnumerateFiles(CommonDirectories.AppTempFolderPath, "*",
                             SearchOption.AllDirectories))
                {
                    try
                    {
                        if (File.GetLastWriteTime(tempFile) < cutoff)
                        {
                            File.Delete(tempFile);
                            removed++;
                        }
                    }
                    catch
                    {
                        // 正在被占用的临时文件跳过。
                    }
                }

                if (removed > 0)
                {
                    issues.Add($"临时目录存在 {removed} 个超过 7 天的残留文件。");
                    fixedItems.Add($"已清理临时目录中 {removed} 个过期文件。");
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            issues.Add($"清理临时目录失败：{ex.Message}");
        }

        // 设置文件损坏时 ConfigureFileHelper 会自动从 .bak 恢复，这里主动触发一次校验。
        try
        {
            var settingsPath = Path.Combine(CommonDirectories.AppRootFolderPath, "Settings.json");
            if (File.Exists(settingsPath))
            {
                var critical = ConfigureFileHelper.Errors.FirstOrDefault(x => x.Critical);
                if (critical != null)
                {
                    issues.Add($"配置文件加载出错：{critical.Exception.Message}");
                    var backup = settingsPath + ".bak";
                    if (File.Exists(backup))
                    {
                        File.Copy(backup, settingsPath, true);
                        fixedItems.Add("已从 Settings.json.bak 恢复配置文件。");
                        // 已修复的加载错误移出错误列表，避免下次自检重复报告。
                        ConfigureFileHelper.Errors.Remove(critical);
                    }
                    else
                    {
                        issues.Add("未找到 Settings.json.bak，无法自动恢复配置文件。");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            issues.Add($"检查设置文件失败：{ex.Message}");
        }

        // 清理残留的反馈会话并恢复现场（反馈流程运行中时不动当前会话）。
        if (!_isRunning)
        {
            await CleanupResidualSessionAsync(issues, fixedItems);
        }

        // 原生库依赖自动修复。
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var report = await _nativeDependencyService.EnsureAsync(null, cancellationToken);
            if (report == null)
            {
                issues.Add("原生库依赖检查未返回结果。");
            }
            else if (report.RemainingIssues.Count > 0)
            {
                issues.Add($"仍有 {report.RemainingIssues.Count} 项原生库依赖缺失（详见原生库依赖检查）。");
            }
            else
            {
                fixedItems.Add($"原生库依赖检查通过（已还原 {report.RestoredFileCount} 个文件）。");
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            issues.Add($"原生库依赖修复失败：{ex.Message}");
        }

        return new SelfCheckReport(issues, fixedItems);
    }

    /// <summary>
    /// 关闭禁止截屏相关设置并立即刷新窗口特征。
    /// 仅改 Settings 属性不会触发 MainWindow.UpdateWindowFeatures()，
    /// 窗口的 WDA_EXCLUDEFROMCAPTURE 仍挂着，截屏时主窗口会被排除，
    /// 所以这里必须显式调用平台服务解除。
    /// </summary>
    private void ApplyCaptureUnblockedWindowFeatures()
    {
        var settings = _settingsService.Settings;
        settings.IsWindowCaptureBlockingEnabled = false;
        settings.IsScreenRecordingModeEnabled = false;
        if (IAppHost.TryGetService<MainWindow>() is { } mainWindow)
        {
            PlatformServices.WindowPlatformService.SetWindowFeature(mainWindow, WindowFeatures.Private, false);
            // 工具窗口标记与主窗口 UpdateWindowFeatures 的判定保持一致：
            // 非编辑模式下应为工具窗口（除非处于窗口模式/屏幕录制模式）。
            var isEditMode = mainWindow.ViewModel?.IsEditMode ?? false;
            PlatformServices.WindowPlatformService.SetWindowFeature(mainWindow, WindowFeatures.ToolWindow, !isEditMode);
        }
    }

    private static async Task WaitForUiAsync(int milliseconds, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(milliseconds, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
    }

    private async Task CaptureAsync(FeedbackSession session, string fileName, string status,
        CancellationToken cancellationToken)
    {
        Report(status);
        var path = Path.Combine(ScreenshotDirectory, fileName);
        var captured = false;
        try
        {
            Directory.CreateDirectory(ScreenshotDirectory);
            if (OperatingSystem.IsWindows())
            {
                var png = FeedbackWin32.CaptureVirtualScreen();
                if (png != null)
                {
                    await File.WriteAllBytesAsync(path, png, cancellationToken);
                    captured = true;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "截图 {FileName} 失败。", fileName);
        }

        if (captured)
        {
            session.Screenshots.Remove(fileName);
            session.Screenshots.Add(fileName);
            SaveSession(session);
        }
        else
        {
            session.Notes.Add($"截图 {fileName} 未成功（当前平台或环境不支持自动截屏）。");
            SaveSession(session);
        }
    }

    private static void MinimizeForegroundWindows(nint keepWindowHandle)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        try
        {
            FeedbackWin32.MinimizeOtherWindows(keepWindowHandle);
        }
        catch (Exception ex)
        {
            // 最小化失败不应中断反馈收集。
            System.Diagnostics.Debug.WriteLine($"最小化前台窗口失败：{ex.Message}");
        }
    }

    private static void RestartApp()
    {
        AppBase.Current.Restart(quiet: true);
    }

    private static Dictionary<string, bool> CaptureOriginalPluginDisabledState()
    {
        var map = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var info in PluginService.PluginLoadedStatus)
        {
            if (!info.IsLocal || string.IsNullOrWhiteSpace(info.PluginFolderPath))
            {
                continue;
            }
            var marker = Path.Combine(info.PluginFolderPath, ".disabled");
            map[info.PluginFolderPath] = File.Exists(marker);
        }
        return map;
    }

    private static void SetAllPluginsEnabled(bool enabled)
    {
        foreach (var info in PluginService.PluginLoadedStatus)
        {
            if (!info.IsLocal || string.IsNullOrWhiteSpace(info.PluginFolderPath))
            {
                continue;
            }
            try
            {
                var marker = Path.Combine(info.PluginFolderPath, ".disabled");
                if (enabled)
                {
                    if (File.Exists(marker)) File.Delete(marker);
                }
                else
                {
                    if (!File.Exists(marker)) File.WriteAllText(marker, "");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"切换插件 {info.Manifest.Id} 启用状态失败：{ex.Message}");
            }
        }
    }

    private async Task RestoreSessionAsync(FeedbackSession? session)
    {
        if (session == null || !session.OriginalCaptured)
        {
            return;
        }
        try
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var settings = _settingsService.Settings;
                settings.IsWindowCaptureBlockingEnabled = session.OriginalCaptureBlocking;
                settings.IsScreenRecordingModeEnabled = session.OriginalScreenRecordingMode;
                settings.HideOnClass = session.OriginalHideOnClass;
                settings.HideOnFullscreen = session.OriginalHideOnFullscreen;
                settings.HideOnMaxWindow = session.OriginalHideOnMaxWindow;
                if (IAppHost.TryGetService<MainWindow>() is { } mainWindow)
                {
                    if (mainWindow.ViewModel is { } vm)
                    {
                        vm.IsEditMode = false;
                    }
                    PlatformServices.WindowPlatformService.SetWindowFeature(mainWindow, WindowFeatures.Private,
                        session.OriginalCaptureBlocking);
                    var isWindowMode = mainWindow.ViewModel?.IsWindowMode ?? false;
                    PlatformServices.WindowPlatformService.SetWindowFeature(mainWindow, WindowFeatures.ToolWindow,
                        !isWindowMode && !session.OriginalScreenRecordingMode);
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "恢复显示相关设置失败。");
        }

        foreach (var kv in session.OriginalPluginDisabled)
        {
            try
            {
                var marker = Path.Combine(kv.Key, ".disabled");
                if (kv.Value)
                {
                    if (!File.Exists(marker)) File.WriteAllText(marker, "");
                }
                else
                {
                    if (File.Exists(marker)) File.Delete(marker);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "恢复插件启用状态失败：{Path}", kv.Key);
            }
        }
    }

    private async Task CleanupResidualSessionAsync(List<string>? issues, List<string>? fixedItems)
    {
        var residual = TryLoadSession();
        if (residual == null || residual.Stage == FeedbackStage.Completed)
        {
            return;
        }

        issues?.Add("检测到上次未完成的反馈收集会话。");
        await RestoreSessionAsync(residual);
        ClearSession();
        fixedItems?.Add("已清理残留反馈会话并恢复原有设置与插件状态。");
    }

    private static string BuildSelfCheckSummary(SelfCheckReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"发现 {report.Issues.Count} 项，已处理 {report.FixedItems.Count} 项：");
        foreach (var issue in report.Issues)
        {
            sb.AppendLine($"  · 问题：{issue}");
        }
        foreach (var fix in report.FixedItems)
        {
            sb.AppendLine($"  · 修复：{fix}");
        }
        if (report.Issues.Count == 0 && report.FixedItems.Count == 0)
        {
            sb.AppendLine("  未发现需要处理的问题。");
        }
        return sb.ToString();
    }

    private static string BuildPluginManifestReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"收集时间：{DateTimeOffset.Now:o}");
        sb.AppendLine($"插件数量：{PluginService.PluginLoadedStatus.Count}");
        sb.AppendLine();
        foreach (var info in PluginService.PluginLoadedStatus.OrderBy(x => x.Manifest.Id))
        {
            sb.AppendLine($"[{info.Manifest.Id}] {info.Manifest.Name} v{info.Manifest.Version} | 作者：{info.Manifest.Author}" +
                          $" | 启用：{info.IsEnabled} | 本地：{info.IsLocal}");
        }
        return sb.ToString();
    }

    private static void AddTextEntry(ZipArchive archive, string entryName, string content)
    {
        var entry = archive.CreateEntry(entryName);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(content);
    }

    private static void AddDirectoryFiles(ZipArchive archive, string directory, string prefix, string pattern)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }
        foreach (var file in Directory.EnumerateFiles(directory, pattern, SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(file);
            if (string.Equals(name, SessionFileName, StringComparison.Ordinal))
            {
                continue;
            }
            try
            {
                archive.CreateEntryFromFile(file, $"{prefix}/{name}");
            }
            catch
            {
                // 某个配置文件正被占用时跳过它，不中断整体打包。
            }
        }
    }

    private static async Task<string> UploadToFilebinAsync(string zipPath, string fileName,
        CancellationToken cancellationToken)
    {
        var url = $"https://filebin.net/{FilebinName}/{Uri.EscapeDataString(fileName)}";
        using var stream = File.OpenRead(zipPath);
        using var content = new StreamContent(stream);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/zip");
        using var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = content };
        using var response = await SharedHttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Filebin 返回 {(int)response.StatusCode}：{body}");
        }
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("url", out var urlProp) && urlProp.ValueKind == JsonValueKind.String)
            {
                return urlProp.GetString() ?? url;
            }
        }
        catch (JsonException)
        {
            // Filebin 偶尔返回纯文本，使用拼接的 url 即可。
        }
        return url;
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ClassIsland-NLCLI-Feedback/1.0");
        return client;
    }

    private static FeedbackSession? TryLoadSession()
    {
        try
        {
            if (!File.Exists(SessionPath)) return null;
            var json = File.ReadAllText(SessionPath);
            return JsonSerializer.Deserialize<FeedbackSession>(json);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"读取反馈会话失败：{ex.Message}");
            return null;
        }
    }

    private static void SaveSession(FeedbackSession session)
    {
        try
        {
            Directory.CreateDirectory(CommonDirectories.AppConfigPath);
            var tmp = SessionPath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(session, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
            File.Move(tmp, SessionPath, true);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"写入反馈会话失败：{ex.Message}");
        }
    }

    private static void ClearSession()
    {
        try
        {
            if (File.Exists(SessionPath)) File.Delete(SessionPath);
        }
        catch
        {
            // 忽略清理失败。
        }
    }

    public sealed record FeedbackResult(string ZipPath, string? UploadUrl, string? UploadError, string MoreInfoUrl);

    public sealed record SelfCheckReport(IReadOnlyList<string> Issues, IReadOnlyList<string> FixedItems);

    public sealed class FeedbackSession
    {
        public string Id { get; set; } = "";
        public FeedbackStage Stage { get; set; } = FeedbackStage.PrepareAndBaseline;
        public string UserNote { get; set; } = "";
        public string CreatedAt { get; set; } = "";
        public bool OriginalCaptured { get; set; }
        public bool OriginalCaptureBlocking { get; set; }
        public bool OriginalScreenRecordingMode { get; set; }
        public bool OriginalHideOnClass { get; set; }
        public bool OriginalHideOnFullscreen { get; set; }
        public bool OriginalHideOnMaxWindow { get; set; }
        public Dictionary<string, bool> OriginalPluginDisabled { get; set; } = new(StringComparer.Ordinal);
        public List<string> Screenshots { get; set; } = [];
        public List<string> Notes { get; set; } = [];
        public string SelfCheckSummary { get; set; } = "";
        public string? LastZipPath { get; set; }
        public string? LastUploadUrl { get; set; }
        public string? LastError { get; set; }
    }

    public enum FeedbackStage
    {
        PrepareAndBaseline,
        ShowAllAndCapture,
        EnablePluginsAndRestart,
        AfterEnablePluginsCapture,
        DisablePluginsAndRestart,
        AfterDisablePluginsCapture,
        PackageAndUpload,
        Completed
    }
}

/// <summary>
/// 仅 Windows 调用的窗口最小化与虚拟屏幕截图辅助（P/Invoke + SkiaSharp）。
/// </summary>
internal static class FeedbackWin32
{
    private const int SW_MINIMIZE = 6;
    private const int SM_XVIRTUALSCREEN = 76;
    private const int SM_YVIRTUALSCREEN = 77;
    private const int SM_CXVIRTUALSCREEN = 78;
    private const int SM_CYVIRTUALSCREEN = 79;
    private const uint SRCCOPY = 0x00CC0020;

    public static void MinimizeOtherWindows(nint keepWindowHandle)
    {
        // 主界面窗口必须保留（否则截图里看不到 ClassIsland），
        // 其余可见顶层窗口（含本应用的设置窗口、其它程序窗口）全部最小化，
        // 只排除桌面/任务栏等系统窗口，避免把桌面图标一起收走。
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd) || hwnd == keepWindowHandle)
            {
                return true;
            }
            var cls = GetClassName(hwnd);
            if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
            {
                return true;
            }
            ShowWindow(hwnd, SW_MINIMIZE);
            return true;
        }, IntPtr.Zero);
    }

    public static byte[]? CaptureVirtualScreen()
    {
        var x = GetSystemMetrics(SM_XVIRTUALSCREEN);
        var y = GetSystemMetrics(SM_YVIRTUALSCREEN);
        var width = GetSystemMetrics(SM_CXVIRTUALSCREEN);
        var height = GetSystemMetrics(SM_CYVIRTUALSCREEN);
        if (width <= 0 || height <= 0)
        {
            return null;
        }
        var source = GetDC(IntPtr.Zero);
        if (source == IntPtr.Zero)
        {
            return null;
        }
        var destination = IntPtr.Zero;
        var dib = IntPtr.Zero;
        var previous = IntPtr.Zero;
        try
        {
            destination = CreateCompatibleDC(source);
            if (destination == IntPtr.Zero) return null;
            var header = new BitmapInfoHeader
            {
                Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                Width = width,
                Height = -height,
                Planes = 1,
                BitCount = 32
            };
            dib = CreateDIBSection(destination, ref header, 0, out var pixels, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero || pixels == IntPtr.Zero) return null;
            previous = SelectObject(destination, dib);
            if (previous == IntPtr.Zero || previous == new IntPtr(-1)) return null;
            if (!BitBlt(destination, 0, 0, width, height, source, x, y, SRCCOPY)) return null;
            GdiFlush();

            using var bitmap = new SKBitmap();
            var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            if (!bitmap.InstallPixels(info, pixels, width * 4)) return null;
            using var png = bitmap.Encode(SKEncodedImageFormat.Png, 90);
            return png?.ToArray();
        }
        finally
        {
            if (previous != IntPtr.Zero && previous != new IntPtr(-1)) SelectObject(destination, previous);
            if (dib != IntPtr.Zero) DeleteObject(dib);
            if (destination != IntPtr.Zero) DeleteDC(destination);
            ReleaseDC(IntPtr.Zero, source);
        }
    }

    private static string GetClassName(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        return GetClassNameW(hwnd, sb, sb.Capacity) > 0 ? sb.ToString() : "";
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, BitCount;
        public uint Compression, SizeImage;
        public int XPixelsPerMeter, YPixelsPerMeter;
        public uint ColorsUsed, ColorsImportant;
    }

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")]
    private static extern int GetClassNameW(IntPtr hwnd, StringBuilder name, int maxCount);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfoHeader info,
        uint usage, out IntPtr pixels, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height,
        IntPtr src, int srcX, int srcY, uint op);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
}
