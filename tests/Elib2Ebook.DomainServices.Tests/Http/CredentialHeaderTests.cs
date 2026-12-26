using System.Net;
using System.Net.Sockets;
using Elib2Ebook.DomainServices.Configs;
using Elib2Ebook.DomainServices.Extensions;

namespace Elib2Ebook.DomainServices.Tests.Http;

public class CredentialHeaderTests
{
    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    /// <summary>
    /// Локальный сервер на один запрос: запоминает заголовки и отвечает 200 либо редиректом
    /// </summary>
    private static (Uri Url, Task<System.Collections.Specialized.NameValueCollection> Headers) Serve(string host, Uri redirectTo = null)
    {
        var url = $"http://{host}:{FreePort()}/";
        var listener = new HttpListener();
        listener.Prefixes.Add(url);
        listener.Start();

        var headers = Task.Run(async () =>
        {
            var context = await listener.GetContextAsync();
            var result = new System.Collections.Specialized.NameValueCollection(context.Request.Headers);
            if (redirectTo != null)
            {
                context.Response.StatusCode = 302;
                context.Response.RedirectLocation = redirectTo.ToString();
            }

            context.Response.Close();
            listener.Close();
            return result;
        });

        return (new Uri(url), headers);
    }

    [Fact]
    public async Task RedirectToAnotherHost_DropsCredentials()
    {
        var target = Serve("localhost");
        var first = Serve("127.0.0.1", target.Url);
        using var config = TestHelpers.CreateConfig();
        config.Client.DefaultRequestHeaders.Add("Authorization", "Bearer SECRET");
        config.Client.DefaultRequestHeaders.Add("Session-Id", "SID");

        using var response = await config.Client.GetAsync(first.Url);

        Assert.Equal("SID", (await first.Headers)["Session-Id"]);
        var headers = await target.Headers;
        Assert.Null(headers["Authorization"]);
        Assert.Null(headers["Session-Id"]);
    }

    [Theory]
    [InlineData("https://a.test/", "http://a.test/", true)]
    [InlineData("https://a.test/", "https://b.test/", true)]
    [InlineData("https://a.test/", "https://a.test/x", false)]
    [InlineData("http://a.test/", "https://a.test/", false)]
    public void MustDropCredentials(string from, string to, bool expected)
    {
        Assert.Equal(expected, BookGetterConfig.MustDropCredentials(new Uri(from), new Uri(to)));
    }

    [Fact]
    public void Token_KeepsCertificateCheckOn()
    {
        Assert.False(BookGetterConfig.SkipCertificateCheck(TestHelpers.CreateOptions(o => o.Token = "t")));
        Assert.False(BookGetterConfig.SkipCertificateCheck(TestHelpers.CreateOptions(o => o.Password = "p")));
        Assert.True(BookGetterConfig.SkipCertificateCheck(TestHelpers.CreateOptions()));
    }

    [Theory]
    [InlineData("https://sitwww.e.invalid/", "https://site.invalid/")]
    [InlineData("https://a.sitwww.e.invalid/", "https://site.invalid/")]
    public void LookalikeHost_IsNotTheSite(string host, string site)
    {
        Assert.False(new Uri(host).IsSameHost(new Uri(site)));
        Assert.False(new Uri(host).IsSameSubDomain(new Uri(site)));
    }

    [Fact]
    public async Task PictureOverPlainHttp_FromHttpsSite_GetsNoCredentials()
    {
        var picture = Serve("127.0.0.1");
        using var config = TestHelpers.CreateConfig();
        config.Client.DefaultRequestHeaders.Add("Authorization", "Bearer SECRET");
        using var getter = new TestGetter(config) { Site = new Uri("https://127.0.0.1/") };

        await getter.Picture(picture.Url);

        Assert.Null((await picture.Headers)["Authorization"]);
    }

    [Theory]
    [InlineData("localhost", false)]
    [InlineData("127.0.0.1", true)]
    public async Task Picture_GetsCredentialsOnlyFromItsSite(string pictureHost, bool sameSite)
    {
        var picture = Serve(pictureHost);
        using var config = TestHelpers.CreateConfig();
        config.Client.DefaultRequestHeaders.Add("Authorization", "Bearer SECRET");
        using var getter = new TestGetter(config) { Site = new Uri(sameSite ? "http://127.0.0.1/" : "https://site.invalid/") };

        await getter.Picture(picture.Url);

        Assert.Equal(sameSite ? "Bearer SECRET" : null, (await picture.Headers)["Authorization"]);
    }
}
