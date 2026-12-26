using System.Net;
using Elib2Ebook.DomainServices.Getters;
using Elib2Ebook.ExternalServices.Bookstab;
using Elib2Ebook.ExternalServices.Litgorod;

namespace Elib2Ebook.ExternalServices.Tests;

public class GetterHangTests
{
    [Fact]
    public async Task Litgorod_GetCalledTwice_DoesNotThrow()
    {
        const string page = "<div class='b-book_item__name'><h1>T</h1></div><div class='b-book_item__author'><a href='/u/1'>A</a></div>";
        using var config = FakeSite.Config(_ => (HttpStatusCode.OK, page), o => o.NoChapters = true);
        using var getter = new LitgorodGetter(config);
        var url = new Uri("https://litgorod.ru/books/view/1");

        await getter.Get(url);
        var book = await getter.Get(url);

        Assert.Equal("T", book.Title);
    }

    [Fact]
    public async Task Bookstab_ClosedChapter_EndsWithError()
    {
        const string book = "{\"book\":{\"title\":\"T\",\"user\":{\"name\":\"n\",\"pseudonym\":\"p\"},\"chapters_show\":[{\"id\":1,\"title\":\"c\"}]}}";
        using var config = FakeSite.Config(uri => uri.AbsolutePath.EndsWith("/reader-get/1")
            ? (HttpStatusCode.OK, book)
            : (HttpStatusCode.Forbidden, "{}"));
        using var getter = new BookstabGetter(config) { RetryDelay = TimeSpan.Zero };

        var ex = await Assert.ThrowsAnyAsync<Exception>(() => getter.Get(new Uri("https://bookstab.ru/book/1")).WaitAsync(TimeSpan.FromSeconds(3)));

        Assert.Contains("403", ex.Message);
    }
}
