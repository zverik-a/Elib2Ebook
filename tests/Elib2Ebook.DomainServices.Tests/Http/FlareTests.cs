using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Elib2Ebook.DomainServices.Tests.Http;

public class FlareTests
{
    /// <summary>
    /// Локальные "сайт за Cloudflare" и Flaresolverr: без cookie отдает проверку, с cookie — страницу
    /// </summary>
    [Fact]
    public async Task Challenge_IsSolvedAndPageLoaded()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        var url = $"http://localhost:{port}/";
        using var server = new HttpListener();
        server.Prefixes.Add(url);
        server.Start();

        const string solution = "{\"status\":\"ok\",\"message\":\"\",\"startTimestamp\":1,\"endTimestamp\":2,\"version\":\"3\",\"solution\":{\"url\":\"URL\",\"status\":\"200\",\"response\":\"<html/>\",\"cookies\":[{\"name\":\"cf_clearance\",\"value\":\"abc\",\"domain\":\"localhost\",\"path\":\"/\"}],\"userAgent\":\"UA\"}}";
        _ = Task.Run(async () =>
        {
            while (server.IsListening)
            {
                var context = await server.GetContextAsync();
                context.Response.Headers["Server"] = "cloudflare";
                string body;
                if (context.Request.RawUrl!.StartsWith("/v1"))
                {
                    context.Response.ContentType = "application/json";
                    body = solution.Replace("URL", url);
                }
                else if (context.Request.Headers["Cookie"]?.Contains("cf_clearance") == true)
                {
                    body = "REAL PAGE";
                }
                else
                {
                    context.Response.StatusCode = 403;
                    body = "<title>Just a moment...</title>";
                }

                await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body));
                context.Response.Close();
            }
        });

        using var config = TestHelpers.CreateConfig(o => o.Flare = url);

        using var response = await config.Client.GetAsync(url + "page");

        Assert.Equal("REAL PAGE", await response.Content.ReadAsStringAsync());
    }
}
