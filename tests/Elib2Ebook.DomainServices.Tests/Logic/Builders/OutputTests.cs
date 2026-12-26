using System.IO.Compression;
using System.Text;
using Elib2Ebook.Domain.Book;
using Elib2Ebook.Domain.Common;
using Elib2Ebook.DomainServices.Builders;
using Elib2Ebook.DomainServices.Misc;
using Microsoft.Extensions.Logging.Abstractions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Elib2Ebook.DomainServices.Tests.Logic.Builders;

public class OutputTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("elib2ebook-tests").FullName;

    public void Dispose()
    {
        Directory.Delete(_dir, true);
    }

    private static Book Book(params Chapter[] chapters) => new(new Uri("https://example.com/b"))
    {
        Title = "t",
        Author = new Author("a"),
        Chapters = chapters,
    };

    private async Task<TempFile> File_(string name, byte[] bytes) => await TempFile.Create(null, _dir, name, bytes);

    private async Task<string> Build(string format, Book book, bool webp = false)
    {
        var options = TestHelpers.CreateOptions(o =>
        {
            o.SavePath = Path.Combine(_dir, "out");
            o.Webp = webp;
        });
        await BuilderProvider.Get(format, options, NullLogger.Instance).Build(book);
        return options.SavePath;
    }

    [Fact]
    public async Task JsonAndJsonLite_WriteDifferentFiles()
    {
        await Build("json", Book());
        var path = await Build("json_lite", Book());

        Assert.Equal(2, Directory.GetFiles(path).Length);
    }

    [Fact]
    public async Task Additional_ChaptersWithSameTitle_KeepBothPictures()
    {
        var one = new Chapter { Title = "Extra", Images = [await File_("x.png", [1])] };
        var two = new Chapter { Title = "Extra", Images = [await File_("y.png", [2])] };
        var path = Path.Combine(_dir, "out");

        await new AdditionaFileBuilder(TestHelpers.CreateOptions(o =>
        {
            o.SavePath = path;
            o.Additional = true;
        }), NullLogger.Instance).Build(Book(one, two));

        Assert.Equal(2, Directory.GetFiles(path, "*.png", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public async Task LongCjkTitle_Saves()
    {
        var book = Book();
        book.Title = new string('书', 150);

        var path = await Build("txt", book);

        var name = Path.GetFileName(Directory.GetFiles(path).Single());
        Assert.InRange(Encoding.UTF8.GetByteCount(name), 100, 210);
        Assert.DoesNotContain('\uFFFD', name);
    }

    [Fact]
    public async Task Fb2_JpgHasStandardContentType()
    {
        var chapter = new Chapter { Title = "c", Content = "<p><img src=\"x.jpg\"/></p>", Images = [await File_("x.jpg", [1])] };

        var path = await Build("fb2", Book(chapter));

        Assert.Contains("content-type=\"image/jpeg\"", await File.ReadAllTextAsync(Directory.GetFiles(path).Single()));
    }

    [Fact]
    public async Task Epub_WebpSource_IsLabelledWebpWithoutConversion()
    {
        var chapter = new Chapter { Title = "c", Content = "<p><img src=\"x.webp\"/></p>", Images = [await File_("x.webp", [1])] };

        var path = await Build("epub", Book(chapter));

        using var zip = ZipFile.OpenRead(Directory.GetFiles(path).Single());
        var opf = new StreamReader(zip.Entries.Single(e => e.Name.EndsWith(".opf")).Open()).ReadToEnd();
        Assert.Contains("image/webp", opf);
    }

    [Fact]
    public async Task Tiff_IsNotDecoded()
    {
        using var image = new Image<Rgba32>(4, 4);
        using var stream = new MemoryStream();
        image.SaveAsTiff(stream);
        var chapter = new Chapter { Title = "c", Images = [await File_("x.tiff", stream.ToArray())] };

        var path = await Build("cbz", Book(chapter), webp: true);

        using var zip = ZipFile.OpenRead(Directory.GetFiles(path).Single());
        Assert.EndsWith(".tiff", zip.Entries.Single().Name);
    }
}
