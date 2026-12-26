using System.Net;
using System.Text;
using Elib2Ebook.DomainServices.Configs;
using Elib2Ebook.DomainServices.Misc.TempFolder;
using Microsoft.Extensions.Logging.Abstractions;

namespace Elib2Ebook.ExternalServices.Tests;

/// <summary>
/// Сайт-заглушка: отвечает на запросы геттера без сети
/// </summary>
internal static class FakeSite
{
    private class Handler(Func<Uri, (HttpStatusCode Code, string Body)> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var (code, body) = respond(request.RequestUri);
            var content = new StringContent(body, Encoding.UTF8, body.StartsWith('{') ? "application/json" : "text/html");
            return Task.FromResult(new HttpResponseMessage(code) { Content = content, RequestMessage = request });
        }
    }

    public static BookGetterConfig Config(Func<Uri, (HttpStatusCode, string)> respond, Action<Options> configure = null)
    {
        var options = new Options(["https://test.invalid/"]) { Format = ["epub"] };
        configure?.Invoke(options);
        return new BookGetterConfig(options, new HttpClient(new Handler(respond)), new CookieContainer(), TempFolderFactory.Create(null), NullLogger.Instance);
    }
}
