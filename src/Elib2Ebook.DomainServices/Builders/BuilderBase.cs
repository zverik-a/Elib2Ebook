using Elib2Ebook.Domain.Book;
using Elib2Ebook.Domain.Common;
using Elib2Ebook.DomainServices.Configs;
using Elib2Ebook.DomainServices.Extensions;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace Elib2Ebook.DomainServices.Builders;

public abstract class BuilderBase(Options options, ILogger logger)
{
    protected readonly Options Options = options;
    protected readonly ILogger Logger = logger;

    protected const string WEBP_EXTENSION = ".webp";

    protected abstract string Extension { get; }

    /// <summary>
    ///  Создание файла
    /// </summary>
    /// <param name="book">Книга</param>
    /// <param name="fileName">Имя файла</param>
    protected abstract Task BuildInternal(Book book, string fileName);

    /// <summary>
    /// Получение имени файла
    /// </summary>
    /// <param name="book"></param>
    /// <returns></returns>
    protected virtual string GetFileName(Book book)
        => $"{GetTitle(book)}.{Extension}";

    /// <summary>
    /// Получение полного названия книги
    /// </summary>
    /// <param name="book"></param>
    /// <returns></returns>
    protected virtual string GetTitle(Book book)
        => BookNameBuilder.Build(Options.BookNamePattern, book).Crop(100).CropBytes(200);

    /// <summary>
    ///  Создание  файла
    /// </summary>
    /// <param name="book">Книга</param>
    public async Task Build(Book book)
    {
        var fileName = GetFileName(book);

        if (!string.IsNullOrWhiteSpace(Options.SavePath))
        {
            if (!Directory.Exists(Options.SavePath))
            {
                Directory.CreateDirectory(Options.SavePath);
            }

            fileName = Path.Combine(Options.SavePath, fileName);
        }

        Logger.LogInformation($"Начинаю сохранение книги {fileName.CoverQuotes()}");
        await BuildInternal(book, fileName);

        if (Options.Cover)
        {
            await SaveCover(Options.SavePath, book.Cover, GetTitle(book));
        }

        Logger.LogInformation($"Книга {fileName.CoverQuotes()} успешно сохранена");
    }

    /// <summary>
    /// Сохранение обложки книни в отдельный файл
    /// </summary>
    /// <param name="directory"></param>
    /// <param name="cover"></param>
    /// <param name="name"></param>
    private async Task SaveCover(string directory, TempFile cover, string name)
    {
        if (cover == null)
        {
            return;
        }

        var fileName = $"{name}_cover{cover.Extension}";

        if (!string.IsNullOrWhiteSpace(directory))
        {
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            fileName = Path.Combine(directory, fileName);
        }

        await using var file = File.Create(fileName);
        await using var coverStream = cover.GetStream();
        await coverStream.CopyToAsync(file);
    }

    /// <summary>
    /// Конвертация картинки в WebP в отдельный временный файл. Исходный файл не изменяется,
    /// так как он может использоваться другими форматами (cbz, fb2) в этом же запуске.
    /// </summary>
    /// <returns>null, если картинку конвертировать не нужно или не удалось</returns>
    protected async Task<TempFile> ConvertToWebp(TempFile source)
    {
        var extension = source.Extension?.ToLowerInvariant();
        if (extension is ".svg" or WEBP_EXTENSION)
        {
            return null;
        }

        try
        {
            // TIFF не декодируем: в ImageSharp 2.1 на нем есть известное зависание (GHSA-wmxv-xphr-5c9g)
            await using var stream = source.GetStream();
            if ((await Image.DetectFormatAsync(stream))?.Name == "TIFF")
            {
                return null;
            }

            using var image = await Image.LoadAsync(source.FilePath);
            if (image.Frames.Count > 1)
            {
                // Анимированные картинки оставляем как есть
                return null;
            }

            var maxSize = Options.MaxImageSize;
            if (maxSize > 0 && (image.Width > maxSize || image.Height > maxSize))
            {
                image.Mutate(x => x.Resize(image.Width >= image.Height ? new Size(maxSize, 0) : new Size(0, maxSize)));
            }

            using var output = new MemoryStream();
            await image.SaveAsync(output, new WebpEncoder { Quality = Math.Clamp(Options.WebpQuality, 1, 100) });

            return await TempFile.Create(source.Url, source.Directory, source.Name + "_webp", WEBP_EXTENSION, output.ToArray());
        }
        catch (Exception ex)
        {
            Logger.LogWarning($"Не удалось сконвертировать картинку {source.FullName} в WebP, оставляю исходную. {ex.Message}");
            return null;
        }
    }
}
