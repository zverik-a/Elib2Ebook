using System.Net;
using System.Net.Sockets;
using Elib2Ebook.ExternalServices.BookInBook;
using Elib2Ebook.ExternalServices.MyBook;

namespace Elib2Ebook.ExternalServices.Tests;

public class SiteBehaviourTests
{
    [Theory]
    [InlineData("<div>нет страницы</div>")]
    [InlineData("<div id='PAGE_TEXT'>\"\"</div>")]
    public async Task BookInBook_PageAfterLast_EndsChapter(string afterLast)
    {
        const string book = "<span class='main-info__name'>T</span><a class='author' href='/a'>A</a><a class='chapters-form__chapter' href='/read?id=1&amp;chapter=1'>c</a>";
        using var config = FakeSite.Config(uri => (HttpStatusCode.OK,
            !uri.AbsolutePath.EndsWith("read") ? book :
            uri.Query.EndsWith("page=1") ? "<div id='PAGE_TEXT'>\"line\"</div>" : afterLast));
        using var getter = new BookInBookGetter(config);

        var result = await getter.Get(new Uri("https://bookinbook.ru/book?id=1")).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("<p>line</p>", result.Chapters.Single().Content);
    }

    [Fact]
    public async Task MyBook_LoginGoesThroughProxy()
    {
        var proxy = new TcpListener(IPAddress.Loopback, 0);
        proxy.Start();
        var port = ((IPEndPoint)proxy.LocalEndpoint).Port;
        var connected = Task.Run(async () =>
        {
            using var client = await proxy.AcceptTcpClientAsync();
        });
        using var config = FakeSite.Config(_ => (HttpStatusCode.OK, "{}"), o =>
        {
            o.Proxy = $"http://127.0.0.1:{port}";
            o.Login = "a@test.invalid";
            o.Password = "p";
            o.Timeout = 3;
        });
        using var getter = new MyBookGetter(config);

        await getter.Init();
        await Record.ExceptionAsync(() => getter.Authorize());

        var first = await Task.WhenAny(connected, Task.Delay(TimeSpan.FromSeconds(3)));
        proxy.Stop();
        Assert.Same(connected, first);
    }
}
