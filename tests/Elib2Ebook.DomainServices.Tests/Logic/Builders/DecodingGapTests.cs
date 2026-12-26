using System.Net;
using System.Xml.Linq;
using Elib2Ebook.Domain.Book;
using Elib2Ebook.DomainServices.Configs;
using Elib2Ebook.DomainServices.Extensions;
using Elib2Ebook.DomainServices.Misc;
using Elib2Ebook.DomainServices.Misc.TempFolder;
using Microsoft.Extensions.Logging.Abstractions;

namespace Elib2Ebook.DomainServices.Tests.Logic.Builders;

public class DecodingGapTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("elib2ebook-tests").FullName;

    public void Dispose()
    {
        Directory.Delete(_dir, true);
    }

    private async Task<string> Build(string format, Chapter chapter)
    {
        var book = new Book(new Uri("https://example.com/b")) { Title = "t", Author = new Author("a"), Chapters = [chapter] };
        await BuilderProvider.Get(format, TestHelpers.CreateOptions(o => o.SavePath = _dir), NullLogger.Instance).Build(book);
        return Directory.GetFiles(_dir, "*." + format).Single();
    }

    [Fact]
    public async Task Fb2_LinkText_IsDecoded()
    {
        var content = "<p><a href=\"https://x.invalid/\">link &lt;Маг&gt;</a></p>".AsHtmlDoc().DocumentNode.InnerHtml;

        var xml = XDocument.Load(await Build("fb2", new Chapter { Title = "c", Content = content }));

        Assert.Equal("link <Маг>", xml.Descendants().Single(e => e.Name.LocalName == "a").Value);
    }

    [Fact]
    public async Task Txt_ChapterTitle_IsDecoded()
    {
        var path = await Build("txt", new Chapter { Title = "T &lt;x&gt; &amp; y", Content = "<p>a</p>" });

        Assert.Contains("T <x> & y", await File.ReadAllTextAsync(path));
    }

    [Theory]
    [InlineData("&#X3C;i&#X3E;", "&lt;i&gt;")]
    [InlineData("&#+60;i&#+62;", "&lt;i&gt;")]
    [InlineData("&# 60;i&#62 ;", "&lt;i&gt;")]
    [InlineData("&amp;#+60;i&amp;#+62;", "&lt;i&gt;")]
    [InlineData("a\uE000b", "a\uE000b")]
    public void HtmlDecode_NeverCreatesMarkup(string input, string expected)
    {
        Assert.Equal(expected, input.HtmlDecode());
    }

    private class EmptyHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]), RequestMessage = request });
    }

    [Fact]
    public async Task EmptyPicture_IsCountedAsLost()
    {
        using var config = new BookGetterConfig(TestHelpers.CreateOptions(), new HttpClient(new EmptyHandler()), new CookieContainer(), TempFolderFactory.Create(null), NullLogger.Instance);
        using var getter = new TestGetter(config);

        await getter.Images("<img src='a.png'/>".AsHtmlDoc());

        Assert.Equal(1, config.Failures);
    }
}
