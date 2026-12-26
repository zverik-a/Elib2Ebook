using Elib2Ebook.ExternalServices.ComX;

namespace Elib2Ebook.ExternalServices.Tests;

public class ComXGetterTests
{
    [Fact]
    public void ReadData_ReadsOneJsonValue_IgnoringCodeAfterIt()
    {
        // Как на сайте: после JSON в том же скрипте идет другой код, в котором есть фигурные скобки и точки с запятой
        var html = "<script>window.x=1; window.__DATA__ = {\"news_id\":11542,\"chapters\":[{\"id\":2,\"posi\":2},{\"id\":1,\"posi\":1}],\"title\":\"A; {B}\"}; try { f({a:1}); } catch (e) {}</script>";

        var data = ComXGetter.ReadData(html);

        Assert.Equal(11542, data.GetProperty("news_id").GetInt32());
        Assert.Equal(2, data.GetProperty("chapters").GetArrayLength());
        Assert.Equal("A; {B}", data.GetProperty("title").GetString());
    }

    [Fact]
    public void ReadData_OnChallengePage_PointsToFlare()
    {
        var ex = Assert.Throws<Exception>(() => ComXGetter.ReadData("<html><script>var p = { token: 'x' };</script></html>"));

        Assert.Contains("--flare", ex.Message);
    }
}
