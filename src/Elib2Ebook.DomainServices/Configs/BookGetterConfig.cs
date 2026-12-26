using System.Net;
using System.Net.Security;
using Elib2Ebook.DomainServices.Extensions;
using Elib2Ebook.DomainServices.Misc.TempFolder;
using FlareSolverrSharp;
using Microsoft.Extensions.Logging;

namespace Elib2Ebook.DomainServices.Configs;

public class BookGetterConfig : IDisposable
{
    public readonly ILogger Logger;

    /// <summary>
    /// Следует редиректам (включая HTTPS -> HTTP, так делает часть сайтов), не передавая секреты чужим хостам
    /// и по открытому HTTP. Также выдерживает --delay между запросами.
    /// </summary>
    private class RedirectHandler(HttpMessageHandler innerHandler, ILogger logger) : DelegatingHandler(innerHandler)
    {
        private const int MAX_REDIRECTS = 10;

        public double Delay { get; init; }

        // Общие для всех параллельных запросов: следующий допустимый момент старта запроса
        private readonly object _gate = new();
        private DateTime _nextStart = DateTime.MinValue;

        // DDoS-Guard не присылает Retry-After; блокировка после 429 держится около 5 секунд
        private static readonly TimeSpan TooManyRequestsCooldown = TimeSpan.FromSeconds(6);

        private async Task WaitForTurn(CancellationToken cancellationToken)
        {
            TimeSpan wait;
            lock (_gate)
            {
                var now = DateTime.UtcNow;
                var start = _nextStart > now ? _nextStart : now;
                _nextStart = start + TimeSpan.FromSeconds(Delay);
                wait = start - now;
            }

            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, cancellationToken);
            }
        }

        private void Cooldown()
        {
            lock (_gate)
            {
                var until = DateTime.UtcNow + TooManyRequestsCooldown;
                if (until > _nextStart)
                {
                    _nextStart = until;
                }
            }
        }

        private static bool IsRedirect(HttpResponseMessage response) => response is
        {
            StatusCode: HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect,
            Headers.Location: not null
        };

        private static HttpRequestMessage CreateRedirectRequest(HttpRequestMessage original, HttpResponseMessage response)
        {
            var location = response.Headers.Location!;
            if (!location.IsAbsoluteUri)
            {
                location = new Uri(original.RequestUri!, location);
            }

            // Как в браузерах: 307/308 сохраняют метод и тело, остальные редиректы POST превращают в GET
            var keepMethod = response.StatusCode is HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect || original.Method == HttpMethod.Get;
            var request = new HttpRequestMessage(keepMethod ? original.Method : HttpMethod.Get, location)
            {
                Version = original.Version,
                VersionPolicy = original.VersionPolicy,
                Content = keepMethod ? original.Content : null,
            };

            foreach (var header in original.Headers)
            {
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            foreach (var option in original.Options)
            {
                ((IDictionary<string, object>)request.Options)[option.Key] = option.Value;
            }

            if (MustDropCredentials(original.RequestUri!, location))
            {
                DropCredentials(request);
            }

            return request;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Delay > 0)
            {
                await WaitForTurn(cancellationToken);
            }

            // Здесь заголовки клиента по умолчанию уже добавлены в запрос, поэтому убирать их нужно именно тут
            if (request.Options.TryGetValue(PictureSite, out var site) &&
                (!request.RequestUri!.IsSameSubDomain(site) || (site.Scheme == Uri.UriSchemeHttps && request.RequestUri.Scheme == Uri.UriSchemeHttp)))
            {
                DropCredentials(request);
            }

            try
            {
                var response = await base.SendAsync(request, cancellationToken);

                if (Delay > 0 && response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    Cooldown();
                }

                for (var i = 0; i < MAX_REDIRECTS && IsRedirect(response); i++)
                {
                    request = CreateRedirectRequest(request, response);
                    response.Dispose();
                    response = await base.SendAsync(request, cancellationToken);
                }

                return response;
            }
            catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
            {
                logger.LogInformation("Сервер не успевает ответить. Попробуйте увеличить Timeout с помощью параметра -t");
                throw;
            }
            catch (TaskCanceledException ex)
            {
                logger.LogInformation(ex, "Сервер не успевает ответить. Попробуйте увеличить Timeout с помощью параметра -t");
                throw;
            }
            catch (Exception ex)
            {
                logger.LogInformation(ex.Message);
                throw;
            }
        }
    }

    /// <summary>
    /// Метка запроса картинки: адрес сайта, которому принадлежат секреты клиента
    /// </summary>
    public static readonly HttpRequestOptionsKey<Uri> PictureSite = new("elib2ebook.site");

    private static readonly string[] CredentialHeaders =
        ["Authorization", "Cookie", "Session-Id", "Token", "signature", "auth-token", "access-token", "X-AT-Certificate", "X-CSRF-TOKEN", "X-XSRF-TOKEN"];

    /// <summary>
    /// Не должны ли секреты из запроса к from уходить на to: другой хост или переход на открытый HTTP
    /// </summary>
    public static bool MustDropCredentials(Uri from, Uri to) => from.Host != to.Host || (from.Scheme == Uri.UriSchemeHttps && to.Scheme == Uri.UriSchemeHttp);

    public static bool SkipCertificateCheck(Options options) =>
        !options.StrictSsl && string.IsNullOrWhiteSpace(options.Password) && string.IsNullOrWhiteSpace(options.Token);

    private static void DropCredentials(HttpRequestMessage request)
    {
        foreach (var header in CredentialHeaders)
        {
            request.Headers.Remove(header);
        }
    }

    private int _failures;

    /// <summary>
    /// Сколько глав и картинок потеряно: книга сохраняется, но запуск считается неуспешным
    /// </summary>
    public int Failures => _failures;

    public void AddFailure() => Interlocked.Increment(ref _failures);

    public HttpClient Client { get; }

    public Options Options { get; }

    public CookieContainer CookieContainer { get; }

    public bool HasCredentials => !string.IsNullOrWhiteSpace(Options.Login) && !string.IsNullOrWhiteSpace(Options.Password);

    public TempFolder TempFolder { get; }

    public BookGetterConfig(Options options, HttpClient client, CookieContainer cookieContainer, TempFolder tempFolder, ILogger logger)
    {
        Logger = logger;
        Client = client;
        CookieContainer = cookieContainer;
        Options = options;
        TempFolder = tempFolder;
    }

    public void Dispose()
    {
        Client?.Dispose();

        // Папку, созданную нами во временном каталоге, удаляем целиком: картинки глав никто больше не удаляет
        if (Options is { SaveTemp: false, TempPath: null })
        {
            TempFolder?.DeleteForce();
        }
        else
        {
            TempFolder?.Dispose();
        }
    }

    public static BookGetterConfig GetDefault(Options options, ILogger logger)
    {
        var cookieContainer = new CookieContainer();
        var client = CreateClient(options, cookieContainer, logger);

        return new BookGetterConfig(options, client, cookieContainer, TempFolderFactory.Create(options.TempPath), logger);
    }

    private static HttpClientHandler CreateFlareHandler(Options options, CookieContainer container, IWebProxy proxy)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            CookieContainer = container,
            Proxy = proxy,
            UseProxy = proxy != null,
        };

        if (SkipCertificateCheck(options))
        {
            handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;
        }

        return handler;
    }

    public static HttpClient CreateClient(Options options, CookieContainer container, ILogger logger)
    {
        var hasProxy = !string.IsNullOrEmpty(options.Proxy);

        var socketsHandler = new SocketsHttpHandler
        {
            // Редиректы обрабатывает RedirectHandler: встроенный не убирает свои заголовки авторизации сайтов
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            CookieContainer = container,
            Proxy = hasProxy ? new WebProxy(options.Proxy.AsUri()) : null,
            UseProxy = hasProxy,

            // Одно TCP-соединение на хост с мультиплексированием HTTP/2 — меньше шансов попасть под лимиты
            EnableMultipleHttp2Connections = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        };

        // С паролем или токеном проверяем сертификат всегда, чтобы его нельзя было перехватить подменным сертификатом
        if (SkipCertificateCheck(options))
        {
            // У многих сайтов просроченные или самоподписанные сертификаты, поэтому по умолчанию проверка отключена
            socketsHandler.SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, _, _, _) => true,
            };
        }

        // FlareSolverrSharp кладет cookie только в HttpClientHandler, с SocketsHttpHandler он падает
        var networkHandler = string.IsNullOrWhiteSpace(options.Flare) ? (HttpMessageHandler)socketsHandler : CreateFlareHandler(options, container, socketsHandler.Proxy);

        HttpMessageHandler rootHandler = new RedirectHandler(networkHandler, logger)
        {
            Delay = options.Delay,
        };

        if (!string.IsNullOrWhiteSpace(options.Flare))
        {
            var clearanceHandler = new ClearanceHandler(options.Flare)
            {
                MaxTimeout = options.Timeout * 1000,
                InnerHandler = rootHandler,
            };

            if (hasProxy)
            {
                clearanceHandler.ProxyUrl = options.Proxy;
            }

            rootHandler = clearanceHandler;
        }

        return new HttpClient(rootHandler)
        {
            Timeout = TimeSpan.FromSeconds(options.Timeout),
            DefaultRequestVersion = HttpVersion.Version20,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
        };
    }
}
