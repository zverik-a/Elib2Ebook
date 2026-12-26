namespace Elib2Ebook.DomainServices.Tests.Getters;

public class CaptchaTests
{
    [Fact]
    public void NoKeyboard_Throws()
    {
        Assert.Throws<Exception>(() => TestGetter.Captcha(new StringReader(string.Empty)));
    }

    [Fact]
    public void Enter_Continues()
    {
        TestGetter.Captcha(new StringReader("\n"));
    }
}
