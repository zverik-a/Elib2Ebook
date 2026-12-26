using System.IO.Compression;
using System.Text.RegularExpressions;
using Elib2Ebook.Domain.Book;
using Elib2Ebook.Domain.Common;
using Elib2Ebook.DomainServices.Builders;
using Microsoft.Extensions.Logging.Abstractions;

namespace Elib2Ebook.DomainServices.Tests.Logic.Builders;

public class SharedImageTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("elib2ebook-tests").FullName;

    public void Dispose()
    {
        Directory.Delete(_dir, true);
    }

    private async Task<string> Build(string format, string title, byte[] bytes)
    {
        var folder = Path.Combine(_dir, title);
        Directory.CreateDirectory(folder);
        var image = await TempFile.Create(null, folder, "image1.png", bytes);
        Chapter Make(string name) => new() { Title = name, Content = "<p>x<img src=\"image1.png\"/></p>", Images = [image] };
        var book = new Book(new Uri("https://example.com/b")) { Title = title, Author = new Author("a"), Chapters = [Make("one"), Make("two")] };
        var options = TestHelpers.CreateOptions(o => o.SavePath = folder);

        await Elib2Ebook.DomainServices.Misc.BuilderProvider.Get(format, options, NullLogger.Instance).Build(book);

        return Directory.GetFiles(folder, "*." + format).Single();
    }

    [Fact]
    public async Task Epub_StoresSharedImageOnce()
    {
        using var zip = ZipFile.OpenRead(await Build("epub", "t", [1, 2, 3]));

        Assert.Single(zip.Entries, e => e.Name == "image1.png");
    }

    [Fact]
    public async Task Fb2_StoresSharedImageOnce()
    {
        var xml = await File.ReadAllTextAsync(await Build("fb2", "t", [1, 2, 3]));

        Assert.Single(Regex.Matches(xml, "<binary "));
    }

    [Fact]
    public async Task ImportedEpubs_WithSameImageName_KeepBothPictures()
    {
        var first = await Build("epub", "first", [1, 1, 1]);
        var second = await Build("epub", "second", [2, 2]);
        using var config = TestHelpers.CreateConfig();
        using var getter = new TestGetter(config);

        var images = new List<TempFile>();
        foreach (var path in new[] { first, second })
        {
            var file = await TempFile.Create(null, config.TempFolder.Path, Guid.NewGuid() + ".epub", await File.ReadAllBytesAsync(path));
            var chapters = (await getter.FromEpub(file)).ToList();
            // одна картинка в двух главах одного epub — один и тот же файл
            Assert.Single(chapters.SelectMany(c => c.Images).Select(i => i.FullName).Distinct());
            images.Add(chapters.SelectMany(c => c.Images).First());
        }

        Assert.Equal([1, 1, 1], images[0].Content);
        Assert.Equal([2, 2], images[1].Content);
    }
}
