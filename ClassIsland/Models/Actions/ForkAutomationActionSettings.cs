using CommunityToolkit.Mvvm.ComponentModel;

namespace ClassIsland.Models.Actions;

/// <summary>「写入文件」行动的设置。</summary>
public class WriteFileActionSettings : ObservableRecipient
{
    private string _path = "";

    public string Path
    {
        get => _path;
        set
        {
            if (value == _path) return;
            _path = value;
            OnPropertyChanged();
        }
    }

    private string _content = "";

    public string Content
    {
        get => _content;
        set
        {
            if (value == _content) return;
            _content = value;
            OnPropertyChanged();
        }
    }

    private bool _append;

    /// <summary>是否追加写入（默认覆盖）。</summary>
    public bool Append
    {
        get => _append;
        set
        {
            if (value == _append) return;
            _append = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「等待直到条件满足」行动的设置。</summary>
public class WaitUntilActionSettings : ObservableRecipient
{
    private int _condition;

    /// <summary>0 = 文件存在；1 = 文件不存在；2 = 进程运行中；3 = 进程未运行；4 = 网络可用；5 = 网络不可用。</summary>
    public int Condition
    {
        get => _condition;
        set
        {
            if (value == _condition) return;
            _condition = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsPathCondition));
            OnPropertyChanged(nameof(IsProcessCondition));
        }
    }

    public bool IsPathCondition => _condition is 0 or 1;

    public bool IsProcessCondition => _condition is 2 or 3;

    private string _path = "";

    public string Path
    {
        get => _path;
        set
        {
            if (value == _path) return;
            _path = value;
            OnPropertyChanged();
        }
    }

    private string _processName = "";

    public string ProcessName
    {
        get => _processName;
        set
        {
            if (value == _processName) return;
            _processName = value;
            OnPropertyChanged();
        }
    }

    private int _timeoutSeconds = 60;

    /// <summary>超时秒数；0 表示一直等待。</summary>
    public int TimeoutSeconds
    {
        get => _timeoutSeconds;
        set
        {
            if (value == _timeoutSeconds) return;
            _timeoutSeconds = value;
            OnPropertyChanged();
        }
    }

    private int _pollMilliseconds = 500;

    public int PollMilliseconds
    {
        get => _pollMilliseconds;
        set
        {
            if (value == _pollMilliseconds) return;
            _pollMilliseconds = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「发送 HTTP 请求」行动的设置。</summary>
public class HttpRequestActionSettings : ObservableRecipient
{
    private string _url = "";

    public string Url
    {
        get => _url;
        set
        {
            if (value == _url) return;
            _url = value;
            OnPropertyChanged();
        }
    }

    private int _method;

    /// <summary>0 = GET；1 = POST；2 = PUT；3 = DELETE。</summary>
    public int Method
    {
        get => _method;
        set
        {
            if (value == _method) return;
            _method = value;
            OnPropertyChanged();
        }
    }

    private string _contentType = "application/json";

    public string ContentType
    {
        get => _contentType;
        set
        {
            if (value == _contentType) return;
            _contentType = value;
            OnPropertyChanged();
        }
    }

    private string _body = "";

    public string Body
    {
        get => _body;
        set
        {
            if (value == _body) return;
            _body = value;
            OnPropertyChanged();
        }
    }

    private int _timeoutSeconds = 10;

    public int TimeoutSeconds
    {
        get => _timeoutSeconds;
        set
        {
            if (value == _timeoutSeconds) return;
            _timeoutSeconds = value;
            OnPropertyChanged();
        }
    }

    private string _responseFile = "";

    /// <summary>可选：把响应正文保存到该文件（留空则不保存）。</summary>
    public string ResponseFile
    {
        get => _responseFile;
        set
        {
            if (value == _responseFile) return;
            _responseFile = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「复制到剪贴板」行动的设置。</summary>
public class ClipboardActionSettings : ObservableRecipient
{
    private string _text = "";

    public string Text
    {
        get => _text;
        set
        {
            if (value == _text) return;
            _text = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「播放提示音 / 朗读文本」行动的设置。</summary>
public class PlayAudioActionSettings : ObservableRecipient
{
    private int _mode;

    /// <summary>0 = 播放音频文件；1 = 朗读文本。</summary>
    public int Mode
    {
        get => _mode;
        set
        {
            if (value == _mode) return;
            _mode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsFileMode));
            OnPropertyChanged(nameof(IsSpeechMode));
        }
    }

    public bool IsFileMode => _mode == 0;

    public bool IsSpeechMode => _mode == 1;

    private string _filePath = "";

    public string FilePath
    {
        get => _filePath;
        set
        {
            if (value == _filePath) return;
            _filePath = value;
            OnPropertyChanged();
        }
    }

    private double _volume = 1.0;

    public double Volume
    {
        get => _volume;
        set
        {
            if (value == _volume) return;
            _volume = value;
            OnPropertyChanged();
        }
    }

    private string _speechText = "";

    public string SpeechText
    {
        get => _speechText;
        set
        {
            if (value == _speechText) return;
            _speechText = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「发送系统通知」行动的设置。</summary>
public class DesktopToastActionSettings : ObservableRecipient
{
    private string _title = "ClassIsland";

    public string Title
    {
        get => _title;
        set
        {
            if (value == _title) return;
            _title = value;
            OnPropertyChanged();
        }
    }

    private string _content = "";

    public string Content
    {
        get => _content;
        set
        {
            if (value == _content) return;
            _content = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「显示/隐藏主界面」行动的设置。</summary>
public class MainWindowVisibilityActionSettings : ObservableRecipient
{
    private int _mode;

    /// <summary>0 = 显示；1 = 隐藏；2 = 切换。</summary>
    public int Mode
    {
        get => _mode;
        set
        {
            if (value == _mode) return;
            _mode = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「截屏并保存」行动的设置。</summary>
public class ScreenshotActionSettings : ObservableRecipient
{
    private string _filePath = "";

    /// <summary>保存路径；留空时保存到用户的「图片」目录。</summary>
    public string FilePath
    {
        get => _filePath;
        set
        {
            if (value == _filePath) return;
            _filePath = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「打开文件、文件夹或网址」行动的设置。</summary>
public class OpenPathActionSettings : ObservableRecipient
{
    private string _target = "";

    public string Target
    {
        get => _target;
        set
        {
            if (value == _target) return;
            _target = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「文件操作」行动的设置。</summary>
public class FileOperationActionSettings : ObservableRecipient
{
    private int _operation;

    /// <summary>0 = 复制；1 = 移动；2 = 删除；3 = 新建目录。</summary>
    public int Operation
    {
        get => _operation;
        set
        {
            if (value == _operation) return;
            _operation = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsDelete));
            OnPropertyChanged(nameof(NeedsDestination));
        }
    }

    public bool IsDelete => _operation == 2;

    public bool NeedsDestination => _operation is 0 or 1;

    private string _source = "";

    public string Source
    {
        get => _source;
        set
        {
            if (value == _source) return;
            _source = value;
            OnPropertyChanged();
        }
    }

    private string _destination = "";

    public string Destination
    {
        get => _destination;
        set
        {
            if (value == _destination) return;
            _destination = value;
            OnPropertyChanged();
        }
    }

    private bool _overwrite = true;

    public bool Overwrite
    {
        get => _overwrite;
        set
        {
            if (value == _overwrite) return;
            _overwrite = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「下载文件」行动的设置。</summary>
public class DownloadFileActionSettings : ObservableRecipient
{
    private string _url = "";

    public string Url
    {
        get => _url;
        set
        {
            if (value == _url) return;
            _url = value;
            OnPropertyChanged();
        }
    }

    private string _filePath = "";

    public string FilePath
    {
        get => _filePath;
        set
        {
            if (value == _filePath) return;
            _filePath = value;
            OnPropertyChanged();
        }
    }

    private int _timeoutSeconds = 60;

    public int TimeoutSeconds
    {
        get => _timeoutSeconds;
        set
        {
            if (value == _timeoutSeconds) return;
            _timeoutSeconds = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「结束进程」行动的设置。</summary>
public class KillProcessActionSettings : ObservableRecipient
{
    private string _processName = "";

    public string ProcessName
    {
        get => _processName;
        set
        {
            if (value == _processName) return;
            _processName = value;
            OnPropertyChanged();
        }
    }

    private bool _includeChildren = true;

    public bool IncludeChildren
    {
        get => _includeChildren;
        set
        {
            if (value == _includeChildren) return;
            _includeChildren = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「自检并自动修复」行动的设置（无额外参数）。</summary>
public class RunSelfCheckActionSettings : ObservableRecipient
{
}

/// <summary>「锁定屏幕」行动的设置（无额外参数）。</summary>
public class LockScreenActionSettings : ObservableRecipient
{
}

/// <summary>「发送 UDP 数据报」行动的设置。</summary>
public class UdpSendActionSettings : ObservableRecipient
{
    private string _host = "127.0.0.1";

    public string Host
    {
        get => _host;
        set
        {
            if (value == _host) return;
            _host = value;
            OnPropertyChanged();
        }
    }

    private int _port = 9999;

    public int Port
    {
        get => _port;
        set
        {
            if (value == _port) return;
            _port = value;
            OnPropertyChanged();
        }
    }

    private string _message = "";

    public string Message
    {
        get => _message;
        set
        {
            if (value == _message) return;
            _message = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「压缩或解压文件」行动的设置。</summary>
public class ZipActionSettings : ObservableRecipient
{
    private int _operation;

    /// <summary>0 = 压缩文件夹为 zip；1 = 解压 zip 到目录。</summary>
    public int Operation
    {
        get => _operation;
        set
        {
            if (value == _operation) return;
            _operation = value;
            OnPropertyChanged();
        }
    }

    private string _source = "";

    public string Source
    {
        get => _source;
        set
        {
            if (value == _source) return;
            _source = value;
            OnPropertyChanged();
        }
    }

    private string _destination = "";

    public string Destination
    {
        get => _destination;
        set
        {
            if (value == _destination) return;
            _destination = value;
            OnPropertyChanged();
        }
    }

    private bool _overwrite = true;

    public bool Overwrite
    {
        get => _overwrite;
        set
        {
            if (value == _overwrite) return;
            _overwrite = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「设置主界面置顶」行动的设置。</summary>
public class MainWindowTopmostActionSettings : ObservableRecipient
{
    private int _mode;

    /// <summary>0 = 置顶；1 = 取消置顶；2 = 切换。</summary>
    public int Mode
    {
        get => _mode;
        set
        {
            if (value == _mode) return;
            _mode = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「系统睡眠或休眠」行动的设置。</summary>
public class SystemSleepActionSettings : ObservableRecipient
{
    private int _mode;

    /// <summary>0 = 睡眠；1 = 休眠（仅 Windows 支持休眠）。</summary>
    public int Mode
    {
        get => _mode;
        set
        {
            if (value == _mode) return;
            _mode = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>「清空朗读队列」行动的设置（无额外参数）。</summary>
public class ClearSpeechActionSettings : ObservableRecipient
{
}

/// <summary>「读取剪贴板到文件」行动的设置。</summary>
public class ReadClipboardActionSettings : ObservableRecipient
{
    private string _filePath = "";

    public string FilePath
    {
        get => _filePath;
        set
        {
            if (value == _filePath) return;
            _filePath = value;
            OnPropertyChanged();
        }
    }

    private bool _append;

    public bool Append
    {
        get => _append;
        set
        {
            if (value == _append) return;
            _append = value;
            OnPropertyChanged();
        }
    }
}
