using System.Net;
using Elib2Ebook.ExternalServices.BookInBook;
using Elib2Ebook.ExternalServices.BookRiver;

namespace Elib2Ebook.ExternalServices.Tests;

public class ReviewTests
{
    [Fact]
    public async Task BookInBook_ServerErrorMidChapter_IsCountedAsLost()
    {
        const string book = "<span class='main-info__name'>T</span><a class='author' href='/a'>A</a><a class='chapters-form__chapter' href='/read?id=1&amp;chapter=1'>c</a>";
        using var config = FakeSite.Config(uri =>
            !uri.AbsolutePath.EndsWith("read") ? (HttpStatusCode.OK, book) :
            uri.Query.EndsWith("page=1") ? (HttpStatusCode.OK, "<div id='PAGE_TEXT'>\"line\"</div>") : (HttpStatusCode.InternalServerError, "error"));
        using var getter = new BookInBookGetter(config);

        await getter.Get(new Uri("https://bookinbook.ru/book?id=1"));

        Assert.Equal(1, config.Failures);
    }

    [Fact]
    public async Task BookRiver_LoginCookie_IsHttpsOnly()
    {
        using var config = FakeSite.Config(_ => (HttpStatusCode.OK, "{\"success\":true,\"token\":\"SECRET\"}"), o =>
        {
            o.Login = "a@test.invalid";
            o.Password = "p";
        });
        using var getter = new BookriverGetter(config);

        await getter.Authorize();

        Assert.True(config.CookieContainer.GetAllCookies().Single().Secure);
    }
}
