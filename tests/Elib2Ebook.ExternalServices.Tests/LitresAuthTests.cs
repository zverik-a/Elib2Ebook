using System.Net;
using System.Text;
using Elib2Ebook.DomainServices.Configs;
using Elib2Ebook.DomainServices.Misc.TempFolder;
using Elib2Ebook.ExternalServices.Litres;
using Microsoft.Extensions.Logging.Abstractions;

namespace Elib2Ebook.ExternalServices.Tests;

public class LitresAuthTests
{
    private class FakeLitres : HttpMessageHandler
    {
        public int Logins { get; private set; }
        public List<string> Sessions { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/auth/login"))
            {
                Logins++;
                return Json("{\"payload\":{\"data\":{\"sid\":\"new\"}}}");
            }

            var session = string.Join("|", request.Headers.GetValues("Session-Id"));
            Sessions.Add(session);
            return session == "old" ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)) : Json("{\"payload\":{\"data\":{}}}");
        }

        private static Task<HttpResponseMessage> Json(string body) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }

    [Fact]
    public void CacheName_DependsOnPassword()
    {
        Assert.NotEqual(LitresGetter.GetCacheName("a@b.c", "one"), LitresGetter.GetCacheName("a@b.c", "two"));
        Assert.Equal(LitresGetter.GetCacheName("a@b.c", "one"), LitresGetter.GetCacheName("a@b.c", "one"));
    }

    [Fact]
    public async Task ExpiredCachedSession_LogsInAgainWithOneSessionHeader()
    {
        var login = $"{Guid.NewGuid():N}@test.invalid";
        var cache = Path.Combine("LitresCache", LitresGetter.GetCacheName(login, "pass"));
        Directory.CreateDirectory("LitresCache");
        await File.WriteAllTextAsync(cache, "{\"sid\":\"old\"}");

        var handler = new FakeLitres();
        var options = new Options(["https://www.litres.ru/book/x-1/"]) { Login = login, Password = "pass", Format = ["epub"] };
        using var config = new BookGetterConfig(options, new HttpClient(handler), new CookieContainer(), TempFolderFactory.Create(null), NullLogger.Instance);
        using var getter = new LitresGetter(config);

        try
        {
            await getter.Authorize();

            Assert.Equal(1, handler.Logins);
            Assert.Equal(["old", "new"], handler.Sessions);
        }
        finally
        {
            File.Delete(cache);
        }
    }
}
