using System.Globalization;
using System.Text.RegularExpressions;
using System.Web;

namespace Elib2Ebook.DomainServices.Extensions;

public static class UriExtension
{
    private static readonly IdnMapping Idn = new();

    public static string GetFileName(this Uri self)
    {
        return self.Segments.Last().Split(":")[0].TrimEnd('/');
    }

    public static Uri MakeRelativeUri(this Uri self, string relative)
    {
        return new(self, relative);
    }

    public static Uri AppendSegment(this Uri self, string segment)
    {
        return new(self.ToString().TrimEnd('/') + "/" + segment.TrimStart('/'));
    }

    public static string GetSegment(this Uri self, int index)
    {
        var builder = new UriBuilder
        {
            Scheme = self.Scheme, Host = self.Host, Path = Regex.Replace(self.AbsolutePath, "/+", "/")
        };

        return builder.Uri.Segments[index].Trim('/');
    }

    public static Uri AppendQueryParameter(this Uri self, string name, object value)
    {
        var query = HttpUtility.ParseQueryString(self.Query);
        query.Add(name, value.ToString());
        return new UriBuilder(self)
        {
            Query = query.ToString()!
        }.Uri;
    }

    public static string GetQueryParameter(this Uri self, string name)
    {
        return HttpUtility.ParseQueryString(self.Query)[name];
    }

    public static Uri ReplaceHost(this Uri self, string newHost)
    {
        return new UriBuilder(self)
        {
            Host = newHost
        }.Uri;
    }

    /// <summary>
    /// Убирается только начальный www.: иначе чужой домен с "www." в середине совпадал бы с нашим
    /// </summary>
    private static string BareHost(Uri uri)
    {
        var host = Idn.GetAscii(uri.Host);
        return host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
    }

    public static bool IsSameHost(this Uri self, Uri url)
    {
        return string.Equals(BareHost(self), BareHost(url), StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSameSubDomain(this Uri self, Uri url)
    {
        return self.IsSameHost(url) || BareHost(self).EndsWith("." + BareHost(url), StringComparison.OrdinalIgnoreCase);
    }
}
