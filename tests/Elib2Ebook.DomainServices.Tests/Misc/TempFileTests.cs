using Elib2Ebook.Domain.Common;

namespace Elib2Ebook.DomainServices.Tests.Misc;

public class TempFileTests
{
    [Fact]
    public async Task Create_FromStream_ReplacesOldContent()
    {
        var dir = Directory.CreateTempSubdirectory("elib2ebook-tests").FullName;
        await TempFile.Create(null, dir, "a.bin", new MemoryStream([1, 1, 1, 1, 1]));

        var file = await TempFile.Create(null, dir, "a.bin", new MemoryStream([2, 2]));

        Assert.Equal([2, 2], file.Content);
        Directory.Delete(dir, true);
    }
}
