using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using ClassIsland.Controls;
using ClassIsland.Controls.ActionSettingsControls;
using ClassIsland.Controls.AttachedSettingsControls;
using ClassIsland.Controls.AuthorizeProvider;
using ClassIsland.Controls.Components;
using ClassIsland.Controls.EditMode;
using ClassIsland.Controls.NotificationEffects;
using ClassIsland.Controls.NotificationProviders;
using ClassIsland.Controls.ProfileTransferProviders;
using ClassIsland.Controls.RuleSettingsControls;
using ClassIsland.Controls.SpeechProviderSettingsControls;
using ClassIsland.Controls.TriggerSettingsControls;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Abstractions.Services.Management;
using ClassIsland.Core.Abstractions.Services.Metadata;
using ClassIsland.Core.Abstractions.Services.SpeechService;
using ClassIsland.Core.Controls.Ruleset;
using ClassIsland.Core.Enums.Profile;
using ClassIsland.Core.Extensions.Registry;
using ClassIsland.Core.Helpers;
using ClassIsland.Core.Models.Logging;
using ClassIsland.Core.Models.Ruleset;
using ClassIsland.Core.Models.XamlTheme;
using ClassIsland.Helpers.ProfileTransferHelpers;
using ClassIsland.Models.Actions;
using ClassIsland.Models.Automation.Triggers;
using ClassIsland.Models.Rules;
using ClassIsland.Platforms.Abstraction;
using ClassIsland.Platforms.Abstraction.Services;
using ClassIsland.Services;
using ClassIsland.Services.AppUpdating;
using ClassIsland.Services.Automation.Actions;
using ClassIsland.Services.Automation.Triggers;
using ClassIsland.Services.Logging;
using ClassIsland.Services.Management;
using ClassIsland.Services.Metadata;
using ClassIsland.Services.NotificationProviders;
using ClassIsland.Services.SpeechService;
using ClassIsland.Services.Weather;
using ClassIsland.ViewModels;
using ClassIsland.ViewModels.EditMode;
using ClassIsland.ViewModels.SettingsPages;
using ClassIsland.Views;
using ClassIsland.Views.MainViewPages;
using ClassIsland.Views.SettingPages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Logging.EventLog;
using Sentry;

namespace ClassIsland;

public partial class App
{
    internal Action<IServiceCollection>? ConfigurePlatformServices { get; set; }

    private void ConfigureServices(HostBuilderContext context, IServiceCollection services)
    {
        ConfigurePlatformServices?.Invoke(services);
        services.AddSingleton<SettingsService>();
        services.AddSingleton<UpdateService>();
        services.AddSingleton<TaskBarIconService>();
        services.AddSingleton<ITaskBarIconService>(provider => provider.GetRequiredService<TaskBarIconService>());
        services.AddSingleton<HeartGestureService>();
        services.AddHostedService(provider => provider.GetRequiredService<HeartGestureService>());
        services.AddSingleton<DevelopmentUpdateService>();
        services.AddSingleton<NativeDependencyService>();
        services.AddSingleton<INotificationHostService, NotificationHostService>();
        services.AddSingleton<INotificationWorkerService, NotificationWorkerService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<IThemeService>(provider => provider.GetRequiredService<ThemeService>());
        services.AddSingleton<MiniInfoProviderHostService>();
        services.AddSingleton<IWeatherService, WeatherService>();
        services.AddSingleton<OpenMeteoCacheService>();
        services.AddSingleton<OpenMeteoQuotaService>();
        services.AddSingleton<FeedbackCollectionService>();
        services.AddSingleton<FileFolderService>();
        services.AddSingleton<IAttachedSettingsHostService, AttachedSettingsHostService>();
        services.AddSingleton<IProfileService, ProfileService>();
        services.AddSingleton<ISplashService, SplashService>();
        services.AddSingleton<IHangService, HangService>();
        services.AddSingleton<ConsoleService>();
        //services.AddHostedService<BootService>();
        services.AddSingleton<DiagnosticService>();
        services.AddSingleton<IManagementService, ManagementService>();
        services.AddSingleton<AppLogService>();
        services.AddSingleton<IComponentsService, ComponentsService>();
        services.AddSingleton<ILessonsService, LessonsService>();
        services.AddSingleton<IUriNavigationService, UriNavigationService>();
        services.AddHostedService<MemoryWatchDogService>();
        services.AddSingleton<IPluginService, PluginService>();
        services.AddSingleton<IPluginMarketService, PluginMarketService>();
        services.AddSingleton<IRulesetService, RulesetService>();
        services.AddSingleton<IActionService, ActionService>();
        services.AddSingleton<IWindowRuleService, WindowRuleService>();
        services.AddSingleton<IAutomationService, AutomationService>();
        services.AddSingleton<ISpeechService>(GetSpeechService);
        services.AddSingleton<IExactTimeService, ExactTimeService>();
        //services.AddSingleton(typeof(ApplicationCommand), ApplicationCommand);
        services.AddSingleton<IProfileAnalyzeService, ProfileAnalyzeService>();
        services.AddSingleton<IIpcService, IpcService>();
        services.AddSingleton<IAuthorizeService, AuthorizeService>();
        services.AddSingleton<UriTriggerHandlerService>();
        services.AddSingleton<SignalTriggerHandlerService>();
        services.AddSingleton<TrayMenuTriggerHandlerService>();
        services.AddSingleton<IAnnouncementService, AnnouncementService>();
        services.AddSingleton<ILocationService>(PlatformServices.LocationService);
        services.AddSingleton<IXamlThemeService, XamlThemeService>();
        services.AddSingleton<IAudioService, AudioService>();
        services.AddSingleton<ITutorialService, TutorialService>();
        services.AddSingleton<IRefreshingService, RefreshingService>();
        // ViewModels
        services.AddTransient<ProfileSettingsViewModel>();
        services.AddTransient<DevPortalViewModel>();
        services.AddTransient<AppLogsViewModel>();
        services.AddTransient<WelcomeViewModel>();
        services.AddTransient<ClassChangingViewModel>();
        services.AddTransient<DataTransferViewModel>();
        services.AddTransient<ScreenshotHelperViewModel>();
        services.AddTransient<EditModeViewModel>();
        services.AddTransient<TutorialEditorViewModel>();
        services.AddTransient<TutorialCenterViewModel>();
        services.AddTransient<MainViewViewModel>();
        services.AddSingleton<ClassIsland.Models.HomeDateSelectionState>();
        // ViewModels/SettingsPages
        services.AddTransient<GeneralSettingsViewModel>();
        services.AddTransient<InterfaceSettingsViewModel>();
        services.AddTransient<ClockSettingsViewModel>();
        services.AddTransient<AdvancedSettingsViewModel>();
        services.AddTransient<AppearanceSettingsViewModel>();
        services.AddTransient<ComponentsSettingsViewModel>();
        services.AddTransient<NotificationSettingsViewModel>();
        services.AddTransient<WindowSettingsViewModel>();
        services.AddTransient<WeatherSettingsViewModel>();
        services.AddTransient<WeatherDetailSettingsViewModel>();
        services.AddTransient<AutomationSettingsViewModel>();
        services.AddTransient<PluginsSettingsPageViewModel>();
        services.AddTransient<StorageSettingsViewModel>();
        services.AddTransient<ErrorSettingsViewModel>();
        services.AddTransient<ThemesSettingsViewModel>();
        services.AddTransient<DebugPageViewModel>();
        // 变量调试页的更新/打包状态、取消令牌和日志必须跨设置窗口关闭/重开存活：
        // 若用 Transient，关闭窗口会丢弃 ViewModel，后台服务仍把进度推给旧实例，
        // 新实例按钮禁用且取消无效。这里改为单例，配合页面的订阅/退订复用同一份状态。
        services.AddSingleton<ConfigDebugSettingsViewModel>();
        services.AddTransient<RefreshingSettingsViewModel>();
        // Views
        services.AddSingleton<ITopmostEffectPlayer, PhonyTopmostEffectPlayer>();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime)
        {
            services.AddTransient<ITopmostEffectPlayer>(x => x.GetRequiredService<TopmostEffectWindow>());
            services.AddSingleton<TopmostEffectWindow>();
        }
        services.AddSingleton<MainWindow>();
        // services.AddTransient<SplashWindowBase, SplashWindow>();
        // services.AddTransient<FeatureDebugWindow>();
        services.AddSingleton<AppLogsWindow>();
        services.AddTransientView<SettingsWindowNew>();
        services.AddTransientView<ProfileSettingsWindow>();
        services.AddTransient<ClassPlanDetailsWindow>();
        services.AddTransient<WindowRuleDebugWindow>();
        // services.AddTransient<ConfigErrorsWindow>();
        services.AddTransient<TimeAdjustmentWindow>();
        // services.AddTransient<ExcelExportWindow>();
        services.AddTransient<DevPortalWindow>();
        services.AddTransient<WelcomeWindow>();
        services.AddTransient<DataTransferWindow>();
        services.AddTransient<ScreenshotHelperWindow>();
        services.AddTransient<EditModeView>();
        services.AddTransient<TutorialEditorWindow>();
        services.AddSingleton<TutorialCenterWindow>();
        services.AddTransient<TutorialControllerWindow>();
        services.AddTransient<ISplashProvider, SplashWindow>();
        services.AddTransient<MainView>();
        services.AddMainViewPage<TodayMainViewPage>();
        services.AddMainViewPage<WeekMainViewPage>();
        services.AddMainViewPage<MoreMainViewPage>();
        // 设置页面分组
        services.AddSettingsPageGroup("classisland.general", "\uef27", "通用");
        services.AddSettingsPageGroup("classisland.mainwindow", "\uec85", "主界面");
        // 设置页面
        services.AddSettingsPage<GeneralSettingsPage>();
        services.AddSettingsPage<NlcliToolboxSettingsPage>();
        services.AddSettingsPage<InterfaceSettingsPage>();
        services.AddSettingsPage<ClockSettingsPage>();
        services.AddSettingsPage<StorageSettingsPage>();
        services.AddSettingsPage<PrivacySettingsPage>();
        services.AddSettingsPage<RefreshingSettingsPage>();
        services.AddSettingsPage<AdvancedSettingsPage>();
        if (System.OperatingSystem.IsAndroid() || IsDevelopmentBuild)
        {
            services.AddSettingsPage<RealtimeNotificationSettingsPage>();
            services.AddTransient<RealtimeNotificationSettingsViewModel>();
        }
        services.AddSettingsPage<ComponentsSettingsPage>();
        services.AddSettingsPage<AppearanceSettingsPage>();
        services.AddSettingsPage<NotificationSettingsPage>();
        services.AddSettingsPage<WindowSettingsPage>();
        services.AddSettingsPage<WeatherSettingsPage>();
        services.AddSettingsPage<WeatherDetailSettingsPage>();
        services.AddSettingsPage<AutomationSettingsPage>();
        services.AddSettingsPage<PluginsSettingsPage>();
        services.AddSettingsPage<ThemesSettingsPage>();
        // 上游的「测试页面」构造函数里无条件 throw new Exception()，注册进导航后只要点进去
        // 就必然跳「出错啦」错误页。这里不再注册，避免「显示其他调试页面」开关打开后出现
        // 一个点了必报错的入口。（类本身保留，[SettingsPageInfo] 只有注册后才会进导航。）
        // services.AddSettingsPage<TestSettingsPage>();
        services.AddSettingsPage<DebugPage>();
        services.AddSettingsPage<ConfigDebugSettingsPage>();
        // services.AddSettingsPage<DebugBrushesSettingsPage>();
        services.AddSettingsPage<ManagementSettingsPage>();
        services.AddSettingsPage<ManagementCredentialsSettingsPage>();
        services.AddSettingsPage<ManagementPolicySettingsPage>();
        services.AddSettingsPage<ErrorSettingsPage>();
        services.AddSettingsPage<AboutNlcliSettingsPage>();
        services.AddSettingsPage<SettingsNavigationPage>();
        // 主界面组件
        services.AddComponent<TextComponent, TextComponentSettingsControl>();
        services.AddComponent<SeparatorComponent>();
        services.AddComponent<ScheduleComponent, ScheduleComponentSettingsControl>();
        services.AddComponent<DateComponent>();
        services.AddComponent<ClockComponent, ClockComponentSettingsControl>();
        services.AddComponent<WeatherComponent, WeatherComponentSettingsControl>();
        services.AddComponent<CountDownComponent, CountDownComponentSettingsControl>();
        services.AddComponent<SlideComponent, SlideComponentSettingsControl>();
        services.AddComponent<RollingComponent, RollingComponentSettingsControl>();
        services.AddComponent<GroupComponent>();
        services.AddComponent<StackComponent>();
        services.AddComponent<BatteryComponent>();
        services.AddComponent<NetworkStatusComponent>();
        services.AddComponent<MemoryStatusComponent>();
        services.AddComponent<DiskSpaceComponent>();
        services.AddComponent<SystemUptimeComponent>();
        services.AddComponent<CpuUsageComponent>();
        services.AddComponent<TodayProgressComponent>();
        // 提醒提供方
        services.AddNotificationProvider<ClassNotificationProvider, ClassNotificationProviderSettingsControl>();
        services.AddNotificationProvider<AfterSchoolNotificationProvider, AfterSchoolNotificationProviderSettingsControl>();
        services.AddNotificationProvider<WeatherNotificationProvider, WeatherNotificationProviderSettingsControl>();
        services.AddNotificationProvider<ManagementNotificationProvider>();
        services.AddNotificationProvider<ActionNotificationProvider>();
        // // Transients
        // services.AddTransient<ExcelImportWindow>();
        // services.AddTransient<WallpaperPreviewWindow>();
        // Logging
        services.AddLogging(builder =>
        {
            LogMaskingHelper.Rules.Add(new LogMaskRule(new(@"(latitude=)(\d*\.?\d*)"), 2));
            LogMaskingHelper.Rules.Add(new LogMaskRule(new(@"(longitude=)(\d*\.?\d*)"), 2));

            builder.AddFilter<EventLogLoggerProvider>(level => level >= LogLevel.Error);
            builder.AddConsoleFormatter<ClassIslandConsoleFormatter, ConsoleFormatterOptions>();
            builder.AddConsole(console => { console.FormatterName = "classisland"; });
            builder.AddSentry(o =>
            {
                o.InitializeSdk = false;
                o.MinimumBreadcrumbLevel = LogLevel.Information;
                o.EnableLogs = true;
                o.SetBeforeSendLog(log => log.Level < SentryLogLevel.Info ? null : log);
            });
            var debug = false;
#if DEBUG
            debug = true;
#endif
            if (ApplicationCommand.Verbose || debug)
            {
                builder.SetMinimumLevel(LogLevel.Trace);
            }
        });
        services.AddSingleton<ILoggerProvider, SentryLoggerProvider>();
        services.AddSingleton<ILoggerProvider, AppLoggerProvider>();
        services.AddSingleton<ILoggerProvider, FileLoggerProvider>();
        // AttachedSettings
        services.AddAttachedSettingsControl<AfterSchoolNotificationAttachedSettingsControl>();
        services.AddAttachedSettingsControl<ClassNotificationAttachedSettingsControl>();
        if (System.OperatingSystem.IsAndroid())
        {
            services.AddAttachedSettingsControl<RealtimeNotificationAttachedSettingsControl>();
        }
        services.AddAttachedSettingsControl<LessonControlAttachedSettingsControl>();
        services.AddAttachedSettingsControl<WeatherNotificationAttachedSettingsControl>();
        // 触发器
        services.AddTrigger<RulesetChangedTrigger>();
        services.AddTrigger<SignalTrigger, SignalTriggerSettingsControl>();
        services.AddTrigger<UriTrigger, UriTriggerSettingsControl>();
        services.AddTrigger<TrayMenuTrigger, TrayMenuTriggerSettingsControl>();
        services.AddTrigger<CronTrigger, CronTriggerSettingsControl>();
        services.AddTrigger<AppStartupTrigger>();
        services.AddTrigger<AppStoppingTrigger>();
        services.AddTrigger<OnClassTrigger>();
        services.AddTrigger<OnBreakingTimeTrigger>();
        services.AddTrigger<OnAfterSchoolTrigger>();
        services.AddTrigger<CurrentTimeStateChangedTrigger>();
        services.AddTrigger<PreTimePointTrigger, PreTimePointTriggerSettingsControl>();
        services.AddTrigger<SettingsChangedTrigger, SettingsChangedTriggerSettingsControl>();
        services.AddTrigger<AppExceptionTrigger>();
        services.AddTrigger<NetworkStatusChangedTrigger, NetworkStatusChangedTriggerSettingsControl>();
        services.AddTrigger<FileChangedTrigger, FileChangedTriggerSettingsControl>();
        services.AddTrigger<PluginChangedTrigger, PluginChangedTriggerSettingsControl>();
        services.AddTrigger<ProcessChangedTrigger, ProcessChangedTriggerSettingsControl>();
        services.AddTrigger<BatteryThresholdTrigger, BatteryThresholdTriggerSettingsControl>();
        services.AddTrigger<NotificationPlayingTrigger, NotificationPlayingTriggerSettingsControl>();
        services.AddTrigger<ForegroundWindowChangedTrigger, ForegroundWindowChangedTriggerSettingsControl>();
        services.AddTrigger<PowerStatusChangedTrigger, PowerStatusChangedTriggerSettingsControl>();
        services.AddTrigger<ClipboardChangedTrigger, ClipboardChangedTriggerSettingsControl>();
        services.AddTrigger<MemoryUsageTrigger, MemoryUsageTriggerSettingsControl>();
        services.AddTrigger<DiskSpaceLowTrigger, DiskSpaceLowTriggerSettingsControl>();
        services.AddTrigger<IdleTrigger, IdleTriggerSettingsControl>();
        // 规则
        services.AddRule("classisland.test.true", "总是为真", onHandle: _ => true);
        services.AddRule("classisland.test.false", "总是为假", onHandle: _ => false);
        if (!System.OperatingSystem.IsAndroid())
        {
            services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.windows.className", "前台窗口类名", "\uF4A2");
            services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.windows.text", "前台窗口标题", "\uF26B");
            services.AddRule<WindowStatusRuleSettings, WindowStatusRuleSettingsControl>("classisland.windows.status", "前台窗口状态是", "\uEC83");
            services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.windows.processName", "前台窗口进程", "\uF488");
        }
        services.AddRule<CurrentSubjectRuleSettings, CurrentSubjectRuleSettingsControl>("classisland.lessons.currentSubject", "科目是", "\uE215");
        services.AddRule<CurrentSubjectRuleSettings, CurrentSubjectRuleSettingsControl>("classisland.lessons.nextSubject", "下节课科目是", "\uE217");
        services.AddRule<CurrentSubjectRuleSettings, CurrentSubjectRuleSettingsControl>("classisland.lessons.previousSubject", "上节课科目是", "\uE226");
        services.AddRule<TimeStateRuleSettings, TimeStateRuleSettingsControl>("classisland.lessons.timeState", "当前时间状态是", "\uE4C4");
        services.AddRule<CurrentWeatherRuleSettings, CurrentWeatherRuleSettingsControl>("classisland.weather.currentWeather", "当前天气是", "\uE4DC");
        services.AddRule<CurrentWeatherRuleSettings, CurrentWeatherRuleSettingsControl>("classisland.weather.tomorrowWeather", "明天天气是", "\uE4DC");
        services.AddRule<StringMatchingSettings, RulesetStringMatchingSettingsControl>("classisland.weather.hasWeatherAlert", "存在气象预警", "\uF431");
        services.AddRule<RainTimeRuleSettings, RainTimeRuleSettingsControl>("classisland.weather.rainTime", "距离降水开始/结束还剩", "\uF43F");
        services.AddRule<SunRiseSetRuleSettings, SunRiseSetRuleSettingsControl>("classisland.weather.sunRiseSet", "是否日出/日落", "\uE150");
        // 行动提供方
        services.AddAction<SignalTriggerSettings, BroadcastSignalActionSettingsControl>("classisland.broadcastSignal", "广播信号", "\uE561");
        services.AddAction<RunAction, RunActionSettingsControl>();
        services.AddAction<NotificationAction, NotificationActionSettingsControl>();
        services.AddAction<SleepAction, SleepActionSettingsControl>();
        services.AddAction<ModifyAppSettingsAction, ModifyAppSettingsActionSettingsControl>();
        services.AddAction<WeatherNotificationAction, WeatherNotificationActionSettingControl>();
        services.AddAction<AppQuitAction>();
        services.AddAction<AppRestartAction, AppRestartActionSettingsControl>();
        services.AddAction<RestoreBackupAction, RestoreBackupActionSettingsControl>();
        services.AddAction<CreateBackupAction, CreateBackupActionSettingsControl>();
        services.AddAction<WriteFileAction, WriteFileActionSettingsControl>();
        services.AddAction<WaitUntilAction, WaitUntilActionSettingsControl>();
        services.AddAction<HttpRequestAction, HttpRequestActionSettingsControl>();
        services.AddAction<ClipboardAction, ClipboardActionSettingsControl>();
        services.AddAction<PlayAudioAction, PlayAudioActionSettingsControl>();
        services.AddAction<DesktopToastAction, DesktopToastActionSettingsControl>();
        services.AddAction<MainWindowVisibilityAction, MainWindowVisibilityActionSettingsControl>();
        services.AddAction<ScreenshotAction, ScreenshotActionSettingsControl>();
        services.AddAction<OpenPathAction, OpenPathActionSettingsControl>();
        services.AddAction<FileOperationAction, FileOperationActionSettingsControl>();
        services.AddAction<DownloadFileAction, DownloadFileActionSettingsControl>();
        services.AddAction<KillProcessAction, KillProcessActionSettingsControl>();
        services.AddAction<RunSelfCheckAction, RunSelfCheckActionSettingsControl>();
        services.AddAction<LockScreenAction, LockScreenActionSettingsControl>();
        services.AddAction<UdpSendAction, UdpSendActionSettingsControl>();
        services.AddAction<ZipAction, ZipActionSettingsControl>();
        services.AddAction<MainWindowTopmostAction, MainWindowTopmostActionSettingsControl>();
        services.AddAction<SystemSleepAction, SystemSleepActionSettingsControl>();
        services.AddAction<ClearSpeechAction, ClearSpeechActionSettingsControl>();
        services.AddAction<ReadClipboardAction, ReadClipboardActionSettingsControl>();

        // 认证提供方
        services.AddAuthorizeProvider<PasswordAuthorizeProvider>();
        // 语音提供方
        if (System.OperatingSystem.IsWindows()) {
            services.AddSpeechProvider<SystemSpeechService>();
        }
        services.AddSpeechProvider<EdgeTtsService, EdgeTtsSpeechServiceSettingsControl>();
        services.AddSpeechProvider<GptSoVitsService, GptSovitsSpeechServiceSettingsControl>();
        // 天气图标模板
        services.AddWeatherIconTemplate("classisland.weatherIcons.lucide", "Lucide（默认）", (this.FindResource("LucideWeatherIconTemplate") as IDataTemplate)!);
        services.AddWeatherIconTemplate("classisland.weatherIcons.fluentDesign", "Fluent Design", (this.FindResource("FluentDesignWeatherIconTemplate") as IDataTemplate)!);
        services.AddWeatherIconTemplate("classisland.weatherIcons.sfSymbols", "SF Symbols", (this.FindResource("SFSymbolsWeatherIconTemplate") as IDataTemplate)!);
        services.AddWeatherIconTemplate("classisland.weatherIcons.simpleText", "纯文本", (this.FindResource("SimpleTextWeatherIconTemplate") as IDataTemplate)!);
        // 档案迁移提供方
        services.AddProfileTransferProvider<CsesImportProvider>("classisland.profileTransfer.import.cses", "从 CSES 导入", ProfileTransferProviderType.Import, "\ue6cb");
        services.AddProfileTransferProvider<ClassIsland1ImportProvider>("classisland.profileTransfer.import.legacyV1", "从 ClassIsland 1.x 导入", ProfileTransferProviderType.Import, "bitmap(avares://ClassIsland/Assets/AppLogo.png)");
        services.AddProfileTransferProvider<ClassWidgets1ImportProvider>("classisland.profileTransfer.import.classWidgets", "从 Class Widgets 1.2 导入", ProfileTransferProviderType.Import);
        services.AddProfileTransferProvider<ClassWidgets2ImportProvider>("classisland.profileTransfer.import.classWidgets2", "从 Class Widgets 2 导入", ProfileTransferProviderType.Import);
        services.AddProfileTransferProvider("classisland.profileTransfer.export.cses", "导出到 CSES", ProfileTransferProviderType.Export, CsesExportHelper.CsesExportHandler, "\ue6cb");
        // Themes
        // 液态玻璃只是主题页面里的一个可选项，默认仍是 Fluent（见 XamlThemeService.DefaultThemeId）。
        services.AddXamlTheme(new Uri("avares://ClassIsland/XamlThemes/ClassicTheme/Styles.axaml"), new ThemeManifest()
        {
            Id = "classisland.classic",
            Name = "经典",
            Description = "ClassIsland 的经典外观。",
            Banner = "avares://ClassIsland/Assets/XamlThemePreviews/classisland.classic.png",
            Author = "ClassIsland",
            Url = "https://github.com/ClassIsland/ClassIsland"
        });
        services.AddXamlTheme(new Uri("avares://ClassIsland/XamlThemes/FluentTheme/Styles.axaml"), new ThemeManifest()
        {
            Id = "classisland.fluent",
            Name = "Fluent",
            Description = "焕然一新的 ClassIsland 外观。",
            Banner = "avares://ClassIsland/Assets/XamlThemePreviews/classisland.fluent.png",
            Author = "ClassIsland",
            Url = "https://github.com/ClassIsland/ClassIsland",
            VerticalSafeAreaPx = 20
        });
        services.AddXamlTheme(new Uri("avares://ClassIsland/XamlThemes/RectanglesTheme/Styles.axaml"), new ThemeManifest()
        {
            Id = "classisland.rectangles",
            Name = "Rectangles",
            Description = "一次大胆的尝试",
            Banner = "avares://ClassIsland/Assets/XamlThemePreviews/classisland.rectangles.png",
            Author = "ClassIsland",
            Url = "https://github.com/ClassIsland/ClassIsland",
            VerticalSafeAreaPx = 10
        });
        services.AddXamlTheme(new Uri("avares://ClassIsland/XamlThemes/LiquidGlassTheme/Styles.axaml"), new ThemeManifest()
        {
            Id = "classisland.liquidglass",
            Name = "液态玻璃",
            Description = "受 Apple Liquid Glass 启发的玻璃质感外观，带有折射高光、亮边描边与柔和内阴影。",
            Banner = "avares://ClassIsland/Assets/XamlThemePreviews/classisland.liquidglass.png",
            Author = "ClassIsland（移植自 lladlam 的 Liquid Flavored Glass）",
            Url = "https://github.com/lladlam/ClassIsland-Theme-LFG",
            VerticalSafeAreaPx = 20
        });
        // 教程
        if (System.OperatingSystem.IsWindows() || System.OperatingSystem.IsMacOS() || System.OperatingSystem.IsLinux())
        {
            // services.AddTutorialGroupByUri(new Uri("avares://ClassIsland/Assets/Tutorials/classisland.test.json"));
            // services.AddTutorialGroupByUri(new Uri("avares://ClassIsland/Assets/Tutorials/classisland.sp.json"));
            services.AddTutorialGroupByUri(new Uri("avares://ClassIsland/Assets/Tutorials/classisland.getStarted.json"));
        }
        // 提醒效果
        services.AddNotificationEffect("classisland.ripple", "波纹", RippleEffect.Create);
        services.AddNotificationEffect("classisland.confetti", "下彩带", ConfettiEffect.Create);
        services.AddNotificationEffect("classisland.starFountain", "星星喷泉", StarFountainEffect.Create);
        // Plugins
        // 安全模式下仍然扫描插件清单，否则插件页面会是空的，用户无法禁用或卸载出问题的插件。
        if (string.IsNullOrWhiteSpace(ApplicationCommand.ImportV1) && string.IsNullOrWhiteSpace(ApplicationCommand.ImportV2))
        {
            PluginService.InitializePlugins(context, services, loadPluginAssemblies: !ApplicationCommand.Safe);
        }
    }
}
