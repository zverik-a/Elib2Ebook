using System.IO.Compression;
using System.Xml.Linq;
using Elib2Ebook.Domain.Book;
using Elib2Ebook.DomainServices.Extensions;
using Elib2Ebook.DomainServices.Misc;
using Microsoft.Extensions.Logging.Abstractions;

namespace Elib2Ebook.DomainServices.Tests.Logic.Builders;

public class SpecialCharsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("elib2ebook-tests").FullName;

    // Как текст приходит с сайта: сущности и "голый" амперсанд
    private const string SITE_HTML = "<p>Tom &amp; Jerry &lt;b&gt; A & B</p>";
    private const string EXPECTED = "Tom & Jerry <b> A & B";

    public void Dispose()
    {
        Directory.Delete(_dir, true);
    }

    private async Task<string> Build(string format)
    {
        var book = new Book(new Uri("https://example.com/b"))
        {
            Title = "t",
            Author = new Author("a"),
            Chapters = [new Chapter { Title = "R&D \u000B<1>", Content = SITE_HTML.AsHtmlDoc().DocumentNode.InnerHtml }],
        };
        var options = TestHelpers.CreateOptions(o => o.SavePath = _dir);

        await BuilderProvider.Get(format, options, NullLogger.Instance).Build(book);

        return Directory.GetFiles(_dir, "*." + format).Single();
    }

    [Fact]
    public async Task Epub_KeepsSpecialCharacters()
    {
        using var zip = ZipFile.OpenRead(await Build("epub"));
        var entry = zip.Entries.Single(e => e.Name.EndsWith("html") && new StreamReader(e.Open()).ReadToEnd().Contains("Jerry"));

        var xml = XDocument.Load(entry.Open());

        Assert.Contains(xml.Descendants(), e => e.Name.LocalName == "p" && e.Value == EXPECTED);
    }

    [Fact]
    public async Task Fb2_KeepsSpecialCharacters()
    {
        var xml = XDocument.Load(await Build("fb2"));

        Assert.Contains(xml.Descendants(), e => e.Name.LocalName == "p" && e.Value == EXPECTED);
        Assert.Contains(xml.Descendants(), e => e.Name.LocalName == "title" && e.Value == "R&D <1>");
    }

    [Fact]
    public void GetText_DecodesEverything()
    {
        Assert.Equal(EXPECTED, SITE_HTML.AsHtmlDoc().DocumentNode.GetText());
    }
}
