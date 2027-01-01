using Avalonia.Controls;
using Avalonia.Layout;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Actions;

namespace ClassIsland.Controls.ActionSettingsControls;

/// <summary>「写入文件」设置控件。</summary>
public class WriteFileActionSettingsControl : ForkActionSettingsControlBase<WriteFileActionSettings>
{
    public WriteFileActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("文件路径", ForkSettingsControlFactory.TextBox("CurrentSettings.Path", "例如 C:\\ClassIsland\\课表.txt")),
            ForkSettingsControlFactory.Row("写入内容", ForkSettingsControlFactory.TextBox("CurrentSettings.Content", "支持 {time} {date} {datetime} {user} {machine} 与 {{配置变量名}}", multiline: true)),
            ForkSettingsControlFactory.Check("CurrentSettings.Append", "追加写入（不勾选则覆盖原文件）"),
            ForkSettingsControlFactory.Help("路径与内容都支持占位符：{time} {date} {datetime} {user} {machine}，以及 {{变量名}}（读取变量调试里的配置变量）。目录不存在会自动创建。"));
    }
}

/// <summary>「等待直到条件满足」设置控件。</summary>
public class WaitUntilActionSettingsControl : ForkActionSettingsControlBase<WaitUntilActionSettings>
{
    public WaitUntilActionSettingsControl()
    {
        DataContext = this;
        var pathRow = ForkSettingsControlFactory.Row("文件路径",
            ForkSettingsControlFactory.TextBox("CurrentSettings.Path", "要检查的文件完整路径"));
        pathRow.Bind(IsVisibleProperty, new Avalonia.Data.Binding("CurrentSettings.IsPathCondition"));

        var processRow = ForkSettingsControlFactory.Row("进程名",
            ForkSettingsControlFactory.TextBox("CurrentSettings.ProcessName", "进程名（不含 .exe）"));
        processRow.Bind(IsVisibleProperty, new Avalonia.Data.Binding("CurrentSettings.IsProcessCondition"));

        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("条件", ForkSettingsControlFactory.Combo("CurrentSettings.Condition",
                "文件存在", "文件不存在", "进程运行中", "进程未运行", "网络可用", "网络不可用")),
            pathRow,
            processRow,
            ForkSettingsControlFactory.Row("超时（秒，0 为一直等待）", ForkSettingsControlFactory.Number("CurrentSettings.TimeoutSeconds", 0, 86400)),
            ForkSettingsControlFactory.Row("轮询间隔（毫秒）", ForkSettingsControlFactory.Number("CurrentSettings.PollMilliseconds", 50, 60000, 50)));
    }
}

/// <summary>「发送 HTTP 请求」设置控件。</summary>
public class HttpRequestActionSettingsControl : ForkActionSettingsControlBase<HttpRequestActionSettings>
{
    public HttpRequestActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("URL", ForkSettingsControlFactory.TextBox("CurrentSettings.Url", "https://example.com/api")),
            ForkSettingsControlFactory.Row("方法", ForkSettingsControlFactory.Combo("CurrentSettings.Method", "GET", "POST", "PUT", "DELETE")),
            ForkSettingsControlFactory.Row("Content-Type", ForkSettingsControlFactory.TextBox("CurrentSettings.ContentType", "application/json")),
            ForkSettingsControlFactory.Row("请求体", ForkSettingsControlFactory.TextBox("CurrentSettings.Body", "支持占位符，例如 {\"msg\":\"{{PluginCount}}\"}", multiline: true)),
            ForkSettingsControlFactory.Row("超时（秒）", ForkSettingsControlFactory.Number("CurrentSettings.TimeoutSeconds", 1, 300)),
            ForkSettingsControlFactory.Row("响应保存到文件（可选）", ForkSettingsControlFactory.TextBox("CurrentSettings.ResponseFile", "留空则不保存响应内容")),
            ForkSettingsControlFactory.Help("URL、请求体与响应保存路径均支持占位符。非 2xx 响应会按失败处理并写入自动化日志。"));
    }
}

/// <summary>「复制到剪贴板」设置控件。</summary>
public class ClipboardActionSettingsControl : ForkActionSettingsControlBase<ClipboardActionSettings>
{
    public ClipboardActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("文本内容", ForkSettingsControlFactory.TextBox("CurrentSettings.Text", "支持 {time} {date} {datetime} {{配置变量名}} 等占位符", multiline: true)));
    }
}

/// <summary>「播放提示音 / 朗读文本」设置控件。</summary>
public class PlayAudioActionSettingsControl : ForkActionSettingsControlBase<PlayAudioActionSettings>
{
    public PlayAudioActionSettingsControl()
    {
        DataContext = this;

        var filePanel = ForkSettingsControlFactory.Row("音频文件路径",
            ForkSettingsControlFactory.TextBox("CurrentSettings.FilePath", "例如 C:\\ClassIsland\\ding.wav"));
        filePanel.Bind(IsVisibleProperty, new Avalonia.Data.Binding("CurrentSettings.IsFileMode"));

        var volumePanel = ForkSettingsControlFactory.Row("音量（0 ~ 1）",
            ForkSettingsControlFactory.Number("CurrentSettings.Volume", 0, 1, 0.1m));
        volumePanel.Bind(IsVisibleProperty, new Avalonia.Data.Binding("CurrentSettings.IsFileMode"));

        var speechPanel = ForkSettingsControlFactory.Row("朗读文本",
            ForkSettingsControlFactory.TextBox("CurrentSettings.SpeechText", "要朗读的文本，支持占位符", multiline: true));
        speechPanel.Bind(IsVisibleProperty, new Avalonia.Data.Binding("CurrentSettings.IsSpeechMode"));

        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("方式", ForkSettingsControlFactory.Combo("CurrentSettings.Mode", "播放音频文件", "朗读文本")),
            filePanel,
            volumePanel,
            speechPanel);
    }
}

/// <summary>「发送系统通知」设置控件。</summary>
public class DesktopToastActionSettingsControl : ForkActionSettingsControlBase<DesktopToastActionSettings>
{
    public DesktopToastActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("标题", ForkSettingsControlFactory.TextBox("CurrentSettings.Title", "通知标题")),
            ForkSettingsControlFactory.Row("内容", ForkSettingsControlFactory.TextBox("CurrentSettings.Content", "通知正文，支持占位符", multiline: true)));
    }
}

/// <summary>「显示/隐藏主界面」设置控件。</summary>
public class MainWindowVisibilityActionSettingsControl : ForkActionSettingsControlBase<MainWindowVisibilityActionSettings>
{
    public MainWindowVisibilityActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("操作", ForkSettingsControlFactory.Combo("CurrentSettings.Mode", "显示主界面", "隐藏主界面", "切换显示/隐藏")));
    }
}

/// <summary>「截屏并保存」设置控件。</summary>
public class ScreenshotActionSettingsControl : ForkActionSettingsControlBase<ScreenshotActionSettings>
{
    public ScreenshotActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("保存路径（留空自动命名）", ForkSettingsControlFactory.TextBox("CurrentSettings.FilePath", "例如 C:\\Screenshots\\{datetime}.png")),
            ForkSettingsControlFactory.Help("当前仅 Windows 支持截屏。路径支持 {datetime} 等占位符；留空时保存到「图片\\ClassIsland」目录。"));
    }
}

/// <summary>「打开文件、文件夹或网址」设置控件。</summary>
public class OpenPathActionSettingsControl : ForkActionSettingsControlBase<OpenPathActionSettings>
{
    public OpenPathActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("要打开的文件、文件夹或网址", ForkSettingsControlFactory.TextBox("CurrentSettings.Target", "例如 https://example.com 或 C:\\ClassIsland\\data")),
            ForkSettingsControlFactory.Help("支持占位符展开；网址用系统默认浏览器打开，文件/文件夹用系统默认程序打开。"));
    }
}

/// <summary>「文件操作」设置控件。</summary>
public class FileOperationActionSettingsControl : ForkActionSettingsControlBase<FileOperationActionSettings>
{
    public FileOperationActionSettingsControl()
    {
        DataContext = this;
        var destinationRow = ForkSettingsControlFactory.Row("目标路径",
            ForkSettingsControlFactory.TextBox("CurrentSettings.Destination", "目标文件或目录的路径"));
        destinationRow.Bind(IsVisibleProperty, new Avalonia.Data.Binding("CurrentSettings.NeedsDestination"));
        var overwriteCheck = ForkSettingsControlFactory.Check("CurrentSettings.Overwrite", "目标已存在时覆盖");
        overwriteCheck.Bind(IsVisibleProperty, new Avalonia.Data.Binding("CurrentSettings.NeedsDestination"));

        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("操作", ForkSettingsControlFactory.Combo("CurrentSettings.Operation",
                "复制文件/目录", "移动文件/目录", "删除文件/目录", "新建目录")),
            ForkSettingsControlFactory.Row("源路径（新建目录时为要创建的目录）", ForkSettingsControlFactory.TextBox("CurrentSettings.Source", "支持占位符，例如 C:\\ClassIsland\\{date}\\log.txt")),
            destinationRow,
            overwriteCheck,
            ForkSettingsControlFactory.Help("删除操作不可恢复，请确认路径；源与目标路径均支持占位符与环境变量。"));
    }
}

/// <summary>「下载文件」设置控件。</summary>
public class DownloadFileActionSettingsControl : ForkActionSettingsControlBase<DownloadFileActionSettings>
{
    public DownloadFileActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("下载地址", ForkSettingsControlFactory.TextBox("CurrentSettings.Url", "https://example.com/file.zip")),
            ForkSettingsControlFactory.Row("保存路径", ForkSettingsControlFactory.TextBox("CurrentSettings.FilePath", "例如 C:\\Downloads\\file.zip，支持占位符")),
            ForkSettingsControlFactory.Row("超时（秒）", ForkSettingsControlFactory.Number("CurrentSettings.TimeoutSeconds", 1, 3600)),
            ForkSettingsControlFactory.Help("先写入 .download 临时文件，下载成功后再替换目标文件，失败会清理临时文件。"));
    }
}

/// <summary>「结束进程」设置控件。</summary>
public class KillProcessActionSettingsControl : ForkActionSettingsControlBase<KillProcessActionSettings>
{
    public KillProcessActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("进程名（可不带 .exe）", ForkSettingsControlFactory.TextBox("CurrentSettings.ProcessName", "例如 notepad")),
            ForkSettingsControlFactory.Check("CurrentSettings.IncludeChildren", "同时结束子进程"),
            ForkSettingsControlFactory.Help("按进程名结束所有匹配的进程，不会结束 ClassIsland 自身。"));
    }
}

/// <summary>「自检并自动修复」设置控件。</summary>
public class RunSelfCheckActionSettingsControl : ForkActionSettingsControlBase<RunSelfCheckActionSettings>
{
    public RunSelfCheckActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Help("执行 fork 自检：检查并修复缺失目录、损坏配置、原生库依赖等问题，结果写入应用日志。"));
    }
}

/// <summary>「锁定屏幕」设置控件。</summary>
public class LockScreenActionSettingsControl : ForkActionSettingsControlBase<LockScreenActionSettings>
{
    public LockScreenActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Help("锁定当前 Windows 会话（当前仅 Windows 支持）。"));
    }
}

/// <summary>「发送 UDP 数据报」设置控件。</summary>
public class UdpSendActionSettingsControl : ForkActionSettingsControlBase<UdpSendActionSettings>
{
    public UdpSendActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("目标主机（IP 或域名）", ForkSettingsControlFactory.TextBox("CurrentSettings.Host", "例如 192.168.1.100")),
            ForkSettingsControlFactory.Row("端口", ForkSettingsControlFactory.Number("CurrentSettings.Port", 1, 65535)),
            ForkSettingsControlFactory.Row("内容", ForkSettingsControlFactory.TextBox("CurrentSettings.Message", "UTF-8 文本，支持占位符", multiline: true)),
            ForkSettingsControlFactory.Help("向指定主机与端口发送一个 UDP 数据报，适合联动局域网设备。"));
    }
}

/// <summary>「压缩或解压文件」设置控件。</summary>
public class ZipActionSettingsControl : ForkActionSettingsControlBase<ZipActionSettings>
{
    public ZipActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("操作", ForkSettingsControlFactory.Combo("CurrentSettings.Operation", "压缩文件夹为 zip", "解压 zip 到目录")),
            ForkSettingsControlFactory.Row("源路径（要压缩的目录 / 要解压的 zip）", ForkSettingsControlFactory.TextBox("CurrentSettings.Source", "支持占位符")),
            ForkSettingsControlFactory.Row("目标路径（zip 文件 / 解压目录）", ForkSettingsControlFactory.TextBox("CurrentSettings.Destination", "支持占位符；压缩时可指定目录或文件名")),
            ForkSettingsControlFactory.Check("CurrentSettings.Overwrite", "目标已存在时覆盖 / 覆盖解压已有文件"));
    }
}

/// <summary>「设置主界面置顶」设置控件。</summary>
public class MainWindowTopmostActionSettingsControl : ForkActionSettingsControlBase<MainWindowTopmostActionSettings>
{
    public MainWindowTopmostActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("操作", ForkSettingsControlFactory.Combo("CurrentSettings.Mode", "置顶主界面", "取消置顶", "切换置顶状态")));
    }
}

/// <summary>「系统睡眠或休眠」设置控件。</summary>
public class SystemSleepActionSettingsControl : ForkActionSettingsControlBase<SystemSleepActionSettings>
{
    public SystemSleepActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("方式", ForkSettingsControlFactory.Combo("CurrentSettings.Mode", "睡眠", "休眠")),
            ForkSettingsControlFactory.Help("休眠目前仅 Windows 支持；macOS 仅支持睡眠。"));
    }
}

/// <summary>「清空朗读队列」设置控件。</summary>
public class ClearSpeechActionSettingsControl : ForkActionSettingsControlBase<ClearSpeechActionSettings>
{
    public ClearSpeechActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Help("停止当前正在进行的朗读并清空排队中的朗读内容。"));
    }
}

/// <summary>「读取剪贴板到文件」设置控件。</summary>
public class ReadClipboardActionSettingsControl : ForkActionSettingsControlBase<ReadClipboardActionSettings>
{
    public ReadClipboardActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("保存路径", ForkSettingsControlFactory.TextBox("CurrentSettings.FilePath", "例如 C:\\ClassIsland\\clipboard.txt，支持占位符")),
            ForkSettingsControlFactory.Check("CurrentSettings.Append", "追加写入（不勾选则覆盖原文件）"),
            ForkSettingsControlFactory.Help("读取系统剪贴板中的文本并写入指定文件。"));
    }
}
