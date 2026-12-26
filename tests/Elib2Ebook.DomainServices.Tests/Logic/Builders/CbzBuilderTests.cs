using System.IO.Compression;
using Elib2Ebook.Domain.Book;
using Elib2Ebook.Domain.Common;
using Elib2Ebook.DomainServices.Builders;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Elib2Ebook.DomainServices.Tests.Logic.Builders;

public class CbzBuilderTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("elib2ebook-tests").FullName;

    public void Dispose()
    {
        Directory.Delete(_dir, true);
    }

    private static byte[] Png(int width, int height)
    {
        using var image = new Image<Rgba32>(width, height);
        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    private async Task<string[]> BuildAndListEntries(bool webp)
    {
        var png = await TempFile.Create(null, _dir, Guid.NewGuid() + ".png", Png(200, 100));
        var svg = await TempFile.Create(null, _dir, Guid.NewGuid() + ".svg", "<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'/>"u8.ToArray());
        var book = new Book(new Uri("https://example.com/book"))
        {
            Title = "Тест",
            Author = new Author("Автор"),
            Chapters = [new Chapter { Title = "Глава 1", Content = "<p/>", Images = [png, svg] }],
        };

        var options = TestHelpers.CreateOptions(o =>
        {
            o.SavePath = Path.Combine(_dir, webp ? "webp" : "plain");
            o.Webp = webp;
        });

        await new CbzBuilder(options, NullLogger.Instance).Build(book);

        using var zip = ZipFile.OpenRead(Directory.GetFiles(options.SavePath, "*.cbz").Single());
        return zip.Entries.Select(e => e.FullName).ToArray();
    }

    [Fact]
    public async Task WithoutWebp_KeepsOriginalImages()
    {
        Assert.Equal(["00001.png", "00002.svg"], await BuildAndListEntries(webp: false));
    }

    [Fact]
    public async Task WithWebp_ConvertsRasterImages_AndKeepsOrderAndSvg()
    {
        Assert.Equal(["00001.webp", "00002.svg"], await BuildAndListEntries(webp: true));
    }
}
