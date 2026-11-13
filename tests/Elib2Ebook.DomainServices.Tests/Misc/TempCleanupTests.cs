using Elib2Ebook.Domain.Book;
using Elib2Ebook.Domain.Common;
using Elib2Ebook.DomainServices.Builders;
using Elib2Ebook.DomainServices.Configs;
using Microsoft.Extensions.Logging.Abstractions;

namespace Elib2Ebook.DomainServices.Tests.Misc;

public class TempCleanupTests
{
    [Fact]
    public async Task ConfigDispose_DeletesAutoTempFolder_EvenWithImages()
    {
        var config = TestHelpers.CreateConfig();
        await TempFile.Create(null, config.TempFolder.Path, "img.png", [1, 2, 3]);

        config.Dispose();

        Assert.False(Directory.Exists(config.TempFolder.Path));
    }

    [Fact]
    public async Task ConfigDispose_WithSaveTemp_KeepsImages()
    {
        var config = TestHelpers.CreateConfig(o => o.SaveTemp = true);
        await TempFile.Create(null, config.TempFolder.Path, "img.png", [1, 2, 3]);

        config.Dispose();

        Assert.True(Directory.Exists(config.TempFolder.Path));
        Directory.Delete(config.TempFolder.Path, true);
    }

    [Fact]
    public async Task ConfigDispose_UserTempPath_IsNotDeleted()
    {
        var path = Directory.CreateTempSubdirectory("elib2ebook-user-temp").FullName;
        var config = TestHelpers.CreateConfig(o => o.TempPath = path);
        await TempFile.Create(null, path, "img.png", [1, 2, 3]);

        config.Dispose();

        Assert.True(Directory.Exists(path));
        Directory.Delete(path, true);
    }
}

public class BuilderOutputTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("elib2ebook-tests").FullName;

    public void Dispose()
    {
        Directory.Delete(_dir, true);
    }

    private Options Opt() => TestHelpers.CreateOptions(o =>
    {
        o.SavePath = Path.Combine(_dir, "out");
        o.BookNamePattern = "{Book.Title}";
        o.Cover = true;
        o.Additional = true;
        o.AdditionalTypes = [AdditionalTypeEnum.Images];
    });

    private async Task<Book> CreateBook(string title, byte[] cover) => new(new Uri("https://example.com/book"))
    {
        Title = title,
        Author = new Author("Автор"),
        Cover = await TempFile.Create(null, _dir, Guid.NewGuid() + ".png", cover),
        Chapters = [new Chapter { Title = new string('Г', 200), Content = "<p>текст</p>" }],
    };

    [Fact]
    public async Task Cover_SecondSaveWithSmallerCover_OverwritesFile()
    {
        var options = Opt();
        await new TxtBuilder(options, NullLogger.Instance).Build(await CreateBook("Книга", [1, 1, 1, 1, 1, 1]));
        await new TxtBuilder(options, NullLogger.Instance).Build(await CreateBook("Книга", [2, 2]));

        var cover = Directory.GetFiles(options.SavePath, "*_cover*").Single();
        Assert.Equal([2, 2], await File.ReadAllBytesAsync(cover));
    }

    [Fact]
    public async Task Additional_LongCyrillicTitle_DoesNotExceedNameLimit()
    {
        var book = await CreateBook(new string('К', 200), [1]);
        book.Chapters.First().Images = [await TempFile.Create(null, _dir, Guid.NewGuid() + ".png", [1])];

        await new AdditionaFileBuilder(Opt(), NullLogger.Instance).Build(book);

        Assert.Single(Directory.GetFiles(Opt().SavePath, "1.png", SearchOption.AllDirectories));
    }
}
