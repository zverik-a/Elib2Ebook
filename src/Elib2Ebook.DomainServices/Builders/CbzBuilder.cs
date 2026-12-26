using System.Collections.Concurrent;
using System.IO.Compression;
using Elib2Ebook.Domain.Book;
using Elib2Ebook.Domain.Common;
using Elib2Ebook.DomainServices.Configs;
using Microsoft.Extensions.Logging;

namespace Elib2Ebook.DomainServices.Builders;

public class CbzBuilder(Options options, ILogger logger) : BuilderBase(options, logger)
{
    protected override string Extension => "cbz";

    protected override async Task BuildInternal(Book book, string fileName)
    {
        if (File.Exists(fileName))
        {
            File.Delete(fileName);
        }

        var images = book.Chapters.Where(c => c.Images != null).SelectMany(c => c.Images).ToList();
        var converted = new ConcurrentDictionary<string, TempFile>();

        try
        {
            if (Options.Webp)
            {
                // Кодирование в WebP нагружает процессор, поэтому конвертируем параллельно, а пишем в архив по порядку
                var parallel = new ParallelOptions
                {
                    MaxDegreeOfParallelism = Environment.ProcessorCount,
                };

                await Parallel.ForEachAsync(images.DistinctBy(i => i.FullName), parallel, async (image, _) =>
                {
                    var webp = await ConvertToWebp(image);
                    if (webp != null)
                    {
                        converted[image.FullName] = webp;
                    }
                });
            }

            using var archive = ZipFile.Open(fileName, ZipArchiveMode.Create);

            var c = 0;
            foreach (var original in images)
            {
                var image = converted.GetValueOrDefault(original.FullName) ?? original;
                var entry = archive.CreateEntry($"{++c:D5}{image.Extension}", CompressionLevel.Optimal);
                await using var entryStream = entry.Open();
                await using var fileStream = image.GetStream();
                await fileStream.CopyToAsync(entryStream);
            }
        }
        finally
        {
            foreach (var webp in converted.Values)
            {
                webp.Dispose();
            }
        }
    }
}
