using Avalonia.Controls;
using Avalonia.Layout;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Models.Actions;

namespace ClassIsland.Controls.ActionSettingsControls;

/// <summary>「写入文件」设置控件。</summary>
public class WriteFileActionSettingsControl : ActionSettingsControlBase<WriteFileActionSettings>
{
    public WriteFileActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("文件路径", ForkSettingsControlFactory.TextBox("Settings.Path", "例如 C:\\ClassIsland\\课表.txt")),
            ForkSettingsControlFactory.Row("写入内容", ForkSettingsControlFactory.TextBox("Settings.Content", "支持 {time} {date} {datetime} {user} {machine} 与 {{配置变量名}}", multiline: true)),
            ForkSettingsControlFactory.Check("Settings.Append", "追加写入（不勾选则覆盖原文件）"),
            ForkSettingsControlFactory.Help("路径与内容都支持占位符：{time} {date} {datetime} {user} {machine}，以及 {{变量名}}（读取变量调试里的配置变量）。目录不存在会自动创建。"));
    }
}

/// <summary>「等待直到条件满足」设置控件。</summary>
public class WaitUntilActionSettingsControl : ActionSettingsControlBase<WaitUntilActionSettings>
{
    public WaitUntilActionSettingsControl()
    {
        DataContext = this;
        var pathRow = ForkSettingsControlFactory.Row("文件路径",
            ForkSettingsControlFactory.TextBox("Settings.Path", "要检查的文件完整路径"));
        pathRow.Bind(IsVisibleProperty, new Avalonia.Data.Binding("Settings.IsPathCondition"));

        var processRow = ForkSettingsControlFactory.Row("进程名",
            ForkSettingsControlFactory.TextBox("Settings.ProcessName", "进程名（不含 .exe）"));
        processRow.Bind(IsVisibleProperty, new Avalonia.Data.Binding("Settings.IsProcessCondition"));

        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("条件", ForkSettingsControlFactory.Combo("Settings.Condition",
                "文件存在", "文件不存在", "进程运行中", "进程未运行", "网络可用", "网络不可用")),
            pathRow,
            processRow,
            ForkSettingsControlFactory.Row("超时（秒，0 为一直等待）", ForkSettingsControlFactory.Number("Settings.TimeoutSeconds", 0, 86400)),
            ForkSettingsControlFactory.Row("轮询间隔（毫秒）", ForkSettingsControlFactory.Number("Settings.PollMilliseconds", 50, 60000, 50)));
    }
}

/// <summary>「发送 HTTP 请求」设置控件。</summary>
public class HttpRequestActionSettingsControl : ActionSettingsControlBase<HttpRequestActionSettings>
{
    public HttpRequestActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("URL", ForkSettingsControlFactory.TextBox("Settings.Url", "https://example.com/api")),
            ForkSettingsControlFactory.Row("方法", ForkSettingsControlFactory.Combo("Settings.Method", "GET", "POST", "PUT", "DELETE")),
            ForkSettingsControlFactory.Row("Content-Type", ForkSettingsControlFactory.TextBox("Settings.ContentType", "application/json")),
            ForkSettingsControlFactory.Row("请求体", ForkSettingsControlFactory.TextBox("Settings.Body", "支持占位符，例如 {\"msg\":\"{{PluginCount}}\"}", multiline: true)),
            ForkSettingsControlFactory.Row("超时（秒）", ForkSettingsControlFactory.Number("Settings.TimeoutSeconds", 1, 300)),
            ForkSettingsControlFactory.Row("响应保存到文件（可选）", ForkSettingsControlFactory.TextBox("Settings.ResponseFile", "留空则不保存响应内容")),
            ForkSettingsControlFactory.Help("URL、请求体与响应保存路径均支持占位符。非 2xx 响应会按失败处理并写入自动化日志。"));
    }
}

/// <summary>「复制到剪贴板」设置控件。</summary>
public class ClipboardActionSettingsControl : ActionSettingsControlBase<ClipboardActionSettings>
{
    public ClipboardActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("文本内容", ForkSettingsControlFactory.TextBox("Settings.Text", "支持 {time} {date} {datetime} {{配置变量名}} 等占位符", multiline: true)));
    }
}

/// <summary>「播放提示音 / 朗读文本」设置控件。</summary>
public class PlayAudioActionSettingsControl : ActionSettingsControlBase<PlayAudioActionSettings>
{
    public PlayAudioActionSettingsControl()
    {
        DataContext = this;

        var filePanel = ForkSettingsControlFactory.Row("音频文件路径",
            ForkSettingsControlFactory.TextBox("Settings.FilePath", "例如 C:\\ClassIsland\\ding.wav"));
        filePanel.Bind(IsVisibleProperty, new Avalonia.Data.Binding("Settings.IsFileMode"));

        var volumePanel = ForkSettingsControlFactory.Row("音量（0 ~ 1）",
            ForkSettingsControlFactory.Number("Settings.Volume", 0, 1, 0.1m));
        volumePanel.Bind(IsVisibleProperty, new Avalonia.Data.Binding("Settings.IsFileMode"));

        var speechPanel = ForkSettingsControlFactory.Row("朗读文本",
            ForkSettingsControlFactory.TextBox("Settings.SpeechText", "要朗读的文本，支持占位符", multiline: true));
        speechPanel.Bind(IsVisibleProperty, new Avalonia.Data.Binding("Settings.IsSpeechMode"));

        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("方式", ForkSettingsControlFactory.Combo("Settings.Mode", "播放音频文件", "朗读文本")),
            filePanel,
            volumePanel,
            speechPanel);
    }
}

/// <summary>「发送系统通知」设置控件。</summary>
public class DesktopToastActionSettingsControl : ActionSettingsControlBase<DesktopToastActionSettings>
{
    public DesktopToastActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("标题", ForkSettingsControlFactory.TextBox("Settings.Title", "通知标题")),
            ForkSettingsControlFactory.Row("内容", ForkSettingsControlFactory.TextBox("Settings.Content", "通知正文，支持占位符", multiline: true)));
    }
}

/// <summary>「显示/隐藏主界面」设置控件。</summary>
public class MainWindowVisibilityActionSettingsControl : ActionSettingsControlBase<MainWindowVisibilityActionSettings>
{
    public MainWindowVisibilityActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("操作", ForkSettingsControlFactory.Combo("Settings.Mode", "显示主界面", "隐藏主界面", "切换显示/隐藏")));
    }
}

/// <summary>「截屏并保存」设置控件。</summary>
public class ScreenshotActionSettingsControl : ActionSettingsControlBase<ScreenshotActionSettings>
{
    public ScreenshotActionSettingsControl()
    {
        DataContext = this;
        Content = ForkSettingsControlFactory.Root(
            ForkSettingsControlFactory.Row("保存路径（留空自动命名）", ForkSettingsControlFactory.TextBox("Settings.FilePath", "例如 C:\\Screenshots\\{datetime}.png")),
            ForkSettingsControlFactory.Help("当前仅 Windows 支持截屏。路径支持 {datetime} 等占位符；留空时保存到「图片\\ClassIsland」目录。"));
    }
}
