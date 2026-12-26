using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using AngleSharp.Html;
using AngleSharp.Html.Parser;
using HtmlAgilityPack;

namespace Elib2Ebook.DomainServices.Extensions;

public static class StringExtensions
{
    /// <summary>
    /// Конвертация строки в Html документ
    /// </summary>
    /// <param name="self"></param>
    /// <returns></returns>
    public static HtmlDocument AsHtmlDoc(this string self)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(self.HtmlDecode());
        return doc;
    }

    /// <summary>
    /// Конвертация строки в Xhtml документ
    /// </summary>
    /// <param name="self"></param>
    /// <returns></returns>
    public static HtmlDocument AsXHtmlDoc(this string self)
    {
        HtmlNode.ElementsFlags.Remove("style");
        HtmlNode.ElementsFlags.Remove("title");

        var doc = new HtmlDocument
        {
            OptionFixNestedTags = true, OptionAutoCloseOnEnd = true, OptionOutputAsXml = true,
        };

        doc.LoadHtml(self);
        return doc;
    }

    /// <summary>
    /// Удаление из строки запрещенных символов для пути
    /// </summary>
    /// <param name="self"></param>
    /// <returns></returns>
    public static string RemoveInvalidChars(this string self)
    {
        var sb = new StringBuilder(self);
        foreach (var invalidFileNameChar in Path.GetInvalidFileNameChars().Union(['"']))
        {
            sb.Replace(invalidFileNameChar, ' ');
        }

        return sb.ToString().Trim().Trim('.').Trim();
    }

    /// <summary>
    /// Обертывание строки кавычками
    /// </summary>
    /// <param name="self"></param>
    /// <returns></returns>
    public static string CoverQuotes(this string self)
    {
        return "\"" + self + "\"";
    }

    /// <summary>
    /// Обрезка строки
    /// </summary>
    /// <param name="self"></param>
    /// <param name="lenght"></param>
    /// <returns></returns>
    public static string Crop(this string self, int lenght)
    {
        return self.Length > lenght ? self[..lenght] : self;
    }

    /// <summary>
    /// Обрезка по числу байт UTF-8 (лимит имени файла в Linux — 255 байт), не разрывая символы
    /// </summary>
    public static string CropBytes(this string self, int bytes)
    {
        var length = 0;
        var used = 0;
        foreach (var rune in self.EnumerateRunes())
        {
            used += rune.Utf8SequenceLength;
            if (used > bytes)
            {
                break;
            }

            length += rune.Utf16SequenceLength;
        }

        return self[..length];
    }

    /// <summary>
    /// HtmlDecode
    /// </summary>
    /// <param name="self"></param>
    /// <returns></returns>
    public static string HtmlDecode(this string self)
    {
        if (string.IsNullOrWhiteSpace(self))
        {
            return self;
        }

        var temp = DecodeOnce(self);
        while (temp != self)
        {
            self = temp;
            temp = DecodeOnce(self);
        }

        return self.Trim();
    }

    // &lt; и &gt; остаются сущностями: иначе текст вроде "<b>" превратился бы в разметку
    private static string DecodeOnce(string self)
    {
        // Что означает сущность, решает сам декодер: он принимает и "&#+60;", и "&# 60;"
        return Regex.Replace(self, "&[^&;]+;", match => HttpUtility.HtmlDecode(match.Value) switch
        {
            "<" => "&lt;",
            ">" => "&gt;",
            var decoded => decoded,
        });
    }

    /// <summary>
    /// Полное декодирование для обычного текста (названия, имена, ссылки), который не разбирается как разметка
    /// </summary>
    public static string DecodeText(this string self)
    {
        return self?.HtmlDecode().Replace("&lt;", "<").Replace("&gt;", ">");
    }

    public static string CoverTag(this string self, string tag)
    {
        return string.IsNullOrEmpty(tag) ? self : $"<{tag}>{self}</{tag}>";
    }

    public static string CleanInvalidXmlChars(this string self)
    {
        return string.IsNullOrWhiteSpace(self) ? self : Regex.Replace(self, "[\x00-\x08\x0B\x0C\x0E-\x1F]", string.Empty, RegexOptions.Compiled);
    }

    public static string ReplaceNewLine(this string self)
    {
        return string.IsNullOrWhiteSpace(self) ? self : Regex.Replace(self, "\t|\n", " ").CollapseWhitespace().Trim();
    }

    /// <summary>
    /// HtmlEncode
    /// </summary>
    /// <param name="self"></param>
    /// <returns></returns>
    public static string HtmlEncode(this string self)
    {
        return HttpUtility.HtmlEncode(self.Trim());
    }

    public static string CollapseWhitespace(this string self)
    {
        return !string.IsNullOrEmpty(self) ? Regex.Replace(self, @"\s+", " ") : self;
    }

    public static T Deserialize<T>(this string self)
    {
        return JsonSerializer.Deserialize<T>(self);
    }

    public static Uri AsUri(this string self)
    {
        return new(self);
    }

    public static string PrettyHtml(this string self)
    {
        var document = new HtmlParser().ParseDocument(self);

        using var sw = new StringWriter();
        document.ToHtml(sw, new PrettyMarkupFormatter());

        return sw.ToString();
    }
}
