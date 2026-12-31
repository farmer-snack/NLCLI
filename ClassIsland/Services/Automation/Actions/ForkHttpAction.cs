using System;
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
/// 「发送 HTTP 请求」行动：GET/POST/PUT/DELETE，支持请求体、Content-Type 与响应保存。
/// URL、请求体与响应保存路径均支持占位符展开。
/// </summary>
[ActionInfo("classisland.fork.httpRequest", "发送 HTTP 请求", "\ue774", addDefaultToMenu: false)]
public class HttpRequestAction : ActionBase<HttpRequestActionSettings>
{
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    });

    private ILogger<HttpRequestAction>? Logger => IAppHost.TryGetService<ILogger<HttpRequestAction>>();

    protected override async Task OnInvoke()
    {
        await base.OnInvoke();

        var url = ForkTextTemplateHelper.Expand(Settings.Url).Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new InvalidOperationException("未指定请求 URL。");
        }

        var method = Settings.Method switch
        {
            1 => HttpMethod.Post,
            2 => HttpMethod.Put,
            3 => HttpMethod.Delete,
            _ => HttpMethod.Get
        };

        using var request = new HttpRequestMessage(method, url);
        var body = ForkTextTemplateHelper.Expand(Settings.Body);
        if (!string.IsNullOrEmpty(body) || method != HttpMethod.Get)
        {
            var contentType = string.IsNullOrWhiteSpace(Settings.ContentType) ? "text/plain" : Settings.ContentType.Trim();
            request.Content = new StringContent(body, Encoding.UTF8, contentType);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(InterruptCancellationToken);
        var timeout = Math.Max(1, Settings.TimeoutSeconds);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeout));

        using var response = await Client.SendAsync(request, timeoutCts.Token);
        var responseText = await response.Content.ReadAsStringAsync(timeoutCts.Token);
        Logger?.LogInformation("[自动化·HTTP] {Method} {Url} → {StatusCode}（{Length} 字符）",
            method, url, (int)response.StatusCode, responseText.Length);

        var responseFile = ForkTextTemplateHelper.Expand(Settings.ResponseFile).Trim();
        if (!string.IsNullOrWhiteSpace(responseFile))
        {
            responseFile = Environment.ExpandEnvironmentVariables(responseFile);
            var fullPath = Path.GetFullPath(responseFile);
            var dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            await File.WriteAllTextAsync(fullPath, responseText, new UTF8Encoding(false), timeoutCts.Token);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"HTTP 请求失败：{(int)response.StatusCode} {response.ReasonPhrase}。响应内容：{Truncate(responseText, 500)}");
        }
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + "…";
}
