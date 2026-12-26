using System.IO.Compression;
using System.Net;
using Elib2Ebook.Domain.Book;
using Elib2Ebook.Domain.Common;
using Elib2Ebook.DomainServices.Builders;
using Elib2Ebook.DomainServices.Configs;
using Elib2Ebook.DomainServices.Extensions;
using Elib2Ebook.DomainServices.Misc.TempFolder;
using Microsoft.Extensions.Logging.Abstractions;

namespace Elib2Ebook.DomainServices.Tests.Getters;

public class GetterRobustnessTests
{
    private class CountingHandler(HttpStatusCode code) : HttpMessageHandler
    {
        private int _running;

        public int MaxRunning { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var now = Interlocked.Increment(ref _running);
            MaxRunning = Math.Max(MaxRunning, now);
            await Task.Delay(30, cancellationToken);
            Interlocked.Decrement(ref _running);
            return new HttpResponseMessage(code) { Content = new ByteArrayContent([1]), RequestMessage = request };
        }
    }

    private static BookGetterConfig Config(HttpMessageHandler handler, double delay = 0) => new(
        TestHelpers.CreateOptions(o => o.Delay = delay), new HttpClient(handler), new CookieContainer(), TempFolderFactory.Create(null), NullLogger.Instance);

    [Fact]
    public async Task WithDelay_PicturesDownloadOneAtATime()
    {
        var handler = new CountingHandler(HttpStatusCode.OK);
        using var config = Config(handler, delay: 1);
        using var getter = new TestGetter(config);

        await getter.Images("<img src='a.png'/><img src='b.png'/><img src='c.png'/>".AsHtmlDoc());

        Assert.Equal(1, handler.MaxRunning);
    }

    [Fact]
    public async Task LostPicture_IsCounted()
    {
        using var config = Config(new CountingHandler(HttpStatusCode.NotFound));
        using var getter = new TestGetter(config);

        await getter.Images("<img src='a.png'/>".AsHtmlDoc());

        Assert.Equal(1, config.Failures);
    }

    [Fact]
    public async Task ImportedEpub_WithBrokenTocAnchor_Loads()
    {
        var dir = Directory.CreateTempSubdirectory("elib2ebook-tests").FullName;
        var book = new Book(new Uri("https://example.com/b"))
        {
            Title = "t",
            Author = new Author("a"),
            Chapters = [new Chapter { Title = "one", Content = "<p>text</p>" }],
        };
        await new EpubBuilder(TestHelpers.CreateOptions(o => o.SavePath = dir), NullLogger.Instance).Build(book);
        var path = Directory.GetFiles(dir, "*.epub").Single();

        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            var ncx = zip.Entries.Single(e => e.Name.EndsWith(".ncx"));
            string xml;
            using (var reader = new StreamReader(ncx.Open()))
            {
                xml = reader.ReadToEnd();
            }

            var name = ncx.FullName;
            Assert.Contains("html\"", xml);
            ncx.Delete();
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(xml.Replace("html\"", "html#missing.1\""));
        }

        using var config = TestHelpers.CreateConfig();
        using var getter = new TestGetter(config);
        var file = await TempFile.Create(null, config.TempFolder.Path, "a.epub", await File.ReadAllBytesAsync(path));

        var chapters = await getter.FromEpub(file);

        Assert.Contains("text", chapters.Single().Content);
        Directory.Delete(dir, true);
    }
}
