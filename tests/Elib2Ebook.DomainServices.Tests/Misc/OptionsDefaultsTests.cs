using Elib2Ebook.DomainServices.Configs;
using Microsoft.Extensions.Logging.Abstractions;

namespace Elib2Ebook.DomainServices.Tests.Misc;

public class OptionsDefaultsTests
{
    /// <summary>
    /// Веб-версия создает Options через new(), а не разбором командной строки
    /// </summary>
    [Fact]
    public void NewOptions_CanCreateConfig()
    {
        using var config = BookGetterConfig.GetDefault(new Options(), NullLogger.Instance);

        Assert.Equal(TimeSpan.FromSeconds(120), config.Client.Timeout);
    }
}
