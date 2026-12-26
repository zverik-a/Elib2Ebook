using System.Net;
using Elib2Ebook.ExternalServices.TwilightRussia;

namespace Elib2Ebook.ExternalServices.Tests;

public class DecodedTextTests
{
    [Fact]
    public async Task TextWithAngleBrackets_DoesNotBecomeMarkup()
    {
        const string list = "<a class='forumBarA'>T</a><span class='forum_nik'>A</span><table><tr><td class='content-block-forum'><a href='/publ/1'>c</a></td></tr></table>";
        const string chapter = "<div id='msgd'><div>&lt;img src=x onerror=alert(1)&gt;</div></div>";
        using var config = FakeSite.Config(uri => (HttpStatusCode.OK, uri.AbsolutePath.Contains("/publ/") ? chapter : list));
        using var getter = new TwilightRussiaGetter(config);

        var book = await getter.Get(new Uri("https://twilightrussia.ru/forum/1"));

        var result = book.Chapters.Single();
        Assert.Empty(result.Images);
        Assert.DoesNotContain("<img", result.Content);
        Assert.Contains("&lt;img", result.Content);
    }
}
