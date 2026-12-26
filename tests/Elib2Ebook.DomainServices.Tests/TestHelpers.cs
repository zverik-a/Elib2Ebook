using Elib2Ebook.Domain.Book;
using Elib2Ebook.DomainServices.Configs;
using Elib2Ebook.DomainServices.Getters;
using Microsoft.Extensions.Logging.Abstractions;

namespace Elib2Ebook.DomainServices.Tests;

internal static class TestHelpers
{
    public static Options CreateOptions(Action<Options> configure = null)
    {
        var options = new Options(["https://example.com/book/1"])
        {
            Format = ["epub"],
            Timeout = 10,
        };

        configure?.Invoke(options);
        return options;
    }

    public static BookGetterConfig CreateConfig(Action<Options> configure = null)
    {
        return BookGetterConfig.GetDefault(CreateOptions(configure), NullLogger.Instance);
    }
}

/// <summary>
/// Геттер-заглушка, открывающий protected методы GetterBase для тестов
/// </summary>
internal class TestGetter(BookGetterConfig config) : GetterBase(config)
{
    public Uri Site { get; init; } = new("https://test.invalid/");

    protected override Uri SystemUrl => Site;

    public Task<Elib2Ebook.Domain.Common.TempFile> Picture(Uri uri) => SaveImage(uri);

    public IEnumerable<T> Slice<T>(ICollection<T> toc, Func<T, string> selector) => SliceToc(toc, selector);

    public static void Captcha(TextReader input) => WaitForCaptcha(new Uri("https://test.invalid/"), input);

    public Task<IEnumerable<Chapter>> FromEpub(Elib2Ebook.Domain.Common.TempFile file) => FillChaptersFromEpub(file);

    public Task<IEnumerable<Elib2Ebook.Domain.Common.TempFile>> Images(HtmlAgilityPack.HtmlDocument doc) => GetImages(doc, SystemUrl);

    public override Task<Book> Get(Uri url) => throw new NotSupportedException();
}
