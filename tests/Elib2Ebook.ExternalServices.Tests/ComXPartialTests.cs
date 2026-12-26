using System.Net;
using Elib2Ebook.ExternalServices.ComX;

namespace Elib2Ebook.ExternalServices.Tests;

public class ComXPartialTests
{
    [Fact]
    public async Task AllChaptersFail_Throws()
    {
        const string page = "<script>window.__DATA__ = {\"news_id\":1,\"title\":\"T\",\"chapters\":[{\"id\":2,\"posi\":1,\"title\":\"c\"}]};</script>";
        using var config = FakeSite.Config(uri => uri.AbsolutePath.StartsWith("/reader/") ? (HttpStatusCode.OK, "nothing") : (HttpStatusCode.OK, page));
        using var getter = new ComXGetter(config);

        var ex = await Assert.ThrowsAsync<Exception>(() => getter.Get(new Uri("https://com-x.life/1-t.html")));

        Assert.Contains("ни одной главы", ex.Message);
    }
}
