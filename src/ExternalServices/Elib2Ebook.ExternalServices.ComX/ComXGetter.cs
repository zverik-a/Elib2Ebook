using System.Text;
using System.Text.Json;
using Elib2Ebook.Domain.Book;
using Elib2Ebook.DomainServices.Configs;
using Elib2Ebook.DomainServices.Extensions;
using Elib2Ebook.DomainServices.Getters;
using HtmlAgilityPack;
using HtmlAgilityPack.CssSelectors.NetCore;
using Microsoft.Extensions.Logging;

namespace Elib2Ebook.ExternalServices.ComX;

/// <summary>
/// com-x.life закрыт проверкой браузера: обычный HTTP-клиент получает только страницу-заглушку,
/// поэтому для этого сайта нужен --flare (Flaresolverr).
/// </summary>
public class ComXGetter(BookGetterConfig config) : GetterBase(config)
{
    private const string DATA_MARKER = "window.__DATA__ =";

    protected override Uri SystemUrl => new("https://com-x.life/");

    /// <summary>
    /// Данные страницы лежат в inline-скрипте: window.__DATA__ = {...}; дальше в том же скрипте идет другой код,
    /// поэтому читаем ровно одно JSON-значение, а хвост игнорируем.
    /// </summary>
    public static JsonElement ReadData(string html)
    {
        var index = html.IndexOf(DATA_MARKER, StringComparison.Ordinal);
        if (index < 0)
        {
            throw new Exception("На странице нет данных: сайт показал проверку браузера. Запустите Flaresolverr и укажите --flare");
        }

        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(html[(index + DATA_MARKER.Length)..]));
        return JsonElement.ParseValue(ref reader);
    }

    public override async Task<Book> Get(Uri url)
    {
        var doc = await Config.Client.GetHtmlDocWithTriesAsync(url);
        var data = ReadData(doc.Text);

        // Сайт сам сообщает, что массовое скачивание временно закрыто — не обходим это
        if (data.TryGetProperty("bulkdl", out var bulk) && bulk.TryGetProperty("blocked", out var blocked) && blocked.ValueKind == JsonValueKind.True)
        {
            var note = bulk.TryGetProperty("blocked_note", out var n) ? n.GetString() : null;
            throw new Exception($"Сайт ограничил массовое скачивание. {note}".Trim());
        }

        var newsId = data.GetProperty("news_id").GetInt32();
        var cover = doc.QuerySelector("meta[property=og:image]")?.Attributes["content"]?.Value;

        return new Book(url)
        {
            Title = data.GetProperty("title").GetString(),
            Author = new Author("Com-X", SystemUrl),
            Annotation = doc.QuerySelector("meta[property=og:description]")?.Attributes["content"]?.Value,
            Cover = string.IsNullOrWhiteSpace(cover) ? null : await SaveImage(cover.AsUri()),
            Chapters = await FillChapters(data, newsId),
        };
    }

    private async Task<IEnumerable<Chapter>> FillChapters(JsonElement data, int newsId)
    {
        var result = new List<Chapter>();
        if (Config.Options.NoChapters)
        {
            return result;
        }

        // На сайте главы идут от новых к старым, а `posi` — порядковый номер от первой главы
        var toc = SliceToc(
            data.GetProperty("chapters").EnumerateArray().OrderBy(c => c.GetProperty("posi").GetInt32()).ToList(),
            c => c.GetProperty("title").GetString()).ToArray();

        var failed = 0;
        for (var i = 0; i < toc.Length; i++)
        {
            var title = toc[i].GetProperty("title").GetString().ReplaceNewLine();
            Config.Logger.LogInformation($"Загружаю главу [{i + 1}/{toc.Length}] {title.CoverQuotes()}");

            try
            {
                result.Add(await GetChapter(newsId, toc[i].GetProperty("id").GetInt32(), title));
            }
            catch (Exception ex)
            {
                // Повторы уже выполнены внутри GetHtmlDocWithTriesAsync — пропускаем главу, но не всю книгу
                failed++;
                Config.AddFailure();
                Config.Logger.LogError($"Не удалось загрузить главу {title.CoverQuotes()}. {ex.Message}");
            }
        }

        if (failed > 0 && failed == toc.Length)
        {
            throw new Exception("Не удалось загрузить ни одной главы");
        }

        if (failed > 0)
        {
            Config.Logger.LogWarning($"Не загружено глав: {failed} из {toc.Length}");
        }

        return result;
    }

    private async Task<Chapter> GetChapter(int newsId, int chapterId, string title)
    {
        var doc = await Config.Client.GetHtmlDocWithTriesAsync(SystemUrl.MakeRelativeUri($"reader/{newsId}/{chapterId}"));
        var data = ReadData(doc.Text);

        var host = data.GetProperty("host").GetString();
        var sb = new StringBuilder();
        foreach (var image in data.GetProperty("images").EnumerateArray())
        {
            sb.Append($"<img src=\"https://{host}/comix/{image.GetString()}\" />");
        }

        var chapterDoc = sb.AsHtmlDoc();
        return new Chapter
        {
            Title = title,
            Images = await GetImages(chapterDoc, SystemUrl),
            Content = chapterDoc.DocumentNode.InnerHtml,
        };
    }
}
