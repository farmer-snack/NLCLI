using System;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Threading;

using ClassIsland.Core;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Abstractions.Services.SpeechService;
using ClassIsland.Models.Actions;
using ClassIsland.Shared;

namespace ClassIsland.Services.Automation.Actions;

/// <summary>
/// 「复制到剪贴板」行动：把文本写入系统剪贴板。
/// </summary>
[ActionInfo("classisland.fork.copyClipboard", "复制到剪贴板", "\ue8c8", addDefaultToMenu: false)]
public class ClipboardAction : ActionBase<ClipboardActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();
        var text = ForkTextTemplateHelper.Expand(Settings.Text);

        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var window = AppBase.Current.MainWindow;
            var clipboard = window != null ? TopLevel.GetTopLevel(window)?.Clipboard : null;
            if (clipboard == null)
            {
                throw new InvalidOperationException("当前环境无法访问剪贴板。");
            }

            await clipboard.SetTextAsync(text);
        });
    }
}

/// <summary>
/// 「播放提示音 / 朗读文本」行动：播放本地音频文件，或把文本交给语音服务朗读。
/// </summary>
[ActionInfo("classisland.fork.playAudio", "播放提示音或朗读", "\ue767", addDefaultToMenu: false)]
public class PlayAudioAction : ActionBase<PlayAudioActionSettings>
{
    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        if (Settings.Mode == 0)
        {
            var path = ForkTextTemplateHelper.Expand(Settings.FilePath).Trim();
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new InvalidOperationException("未指定音频文件路径。");
            }

            path = Environment.ExpandEnvironmentVariables(path);
            if (!System.IO.File.Exists(path))
            {
                throw new System.IO.FileNotFoundException($"找不到音频文件：{path}");
            }

            var audioService = IAppHost.TryGetService<IAudioService>();
            if (audioService == null)
            {
                throw new InvalidOperationException("当前没有可用的音频服务。");
            }

            var volume = (float)Math.Clamp(Settings.Volume, 0.0, 1.0);
            await audioService.PlayAudioAsync(path, volume, InterruptCancellationToken);
        }
        else
        {
            var text = ForkTextTemplateHelper.Expand(Settings.SpeechText).Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidOperationException("未指定要朗读的文本。");
            }

            var speechService = IAppHost.TryGetService<ISpeechService>();
            if (speechService == null)
            {
                throw new InvalidOperationException("当前没有可用的语音服务。");
            }

            speechService.EnqueueSpeechQueue(text);
        }
    }
}
