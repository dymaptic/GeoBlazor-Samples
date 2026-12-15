using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using dymaptic.GeoBlazor.Sample.Shared.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;


namespace dymaptic.GeoBlazor.Sample.Server;

/// <summary>
///     The cross-origin proxy the samples need for WFS, WMS, and other services that do not send CORS headers. A browser
///     cannot read those responses directly, so the sample page asks its own host, which asks the service.
/// </summary>
/// <remarks>
///     The proxy used to be an open forwarder inside a host that served nothing but samples. It now shares an origin
///     with geoblazor.com's account and staff sessions, so it forwards only to hosts named in
///     <see cref="SampleProxyOptions.AllowedHosts" />, only over HTTPS to the default port, only to addresses outside
///     the private ranges, and only for the response types a map request produces. Every relayed response is also
///     sandboxed, because an allowed host could otherwise hand back a document that runs script on this origin.
/// </remarks>
public static class ServerProxy
{
    /// <summary>
    ///     The name of the rate-limit policy the proxy endpoint requires.
    /// </summary>
    public const string RateLimitPolicy = "sample-proxy";

    /// <summary>
    ///     Registers the proxy's HTTP client, its settings, and its rate limiter.
    /// </summary>
    public static IServiceCollection AddSampleProxy(this IServiceCollection services)
    {
        services.AddOptions<SampleProxyOptions>().BindConfiguration(SampleProxyOptions.SectionName);
        services.AddMemoryCache();

#pragma warning disable EXTEXP0001
        services.AddHttpClient(nameof(ServerProxy))
            .RemoveAllResilienceHandlers()
            .ConfigurePrimaryHttpMessageHandler(CreateUpstreamHandler)
#pragma warning restore EXTEXP0001
            .AddResilienceHandler("ProxyPipeline",
                static builder =>
                {
                    // Outermost, so the whole call including retries is bounded. It sits below the
                    // 100 second HttpClient.Timeout on purpose: this strategy's own timeout produces a
                    // clear 504, where the client's produces an opaque cancellation.
                    builder.AddTimeout(TotalTimeout);

                    builder.AddRetry(new HttpRetryStrategyOptions
                    {
                        BackoffType = DelayBackoffType.Exponential,
                        MaxRetryAttempts = RetryAttemptLimit,
                        MaxDelay = RetryMaxDelay,
                        UseJitter = true,
                        Delay = RetryDelay,
                        ShouldHandle = static args => ValueTask.FromResult(IsRetryable(args.Outcome.Exception,
                            args.Outcome.Result?.StatusCode))
                    });

                    // The breaker is shared by every proxied host, so it counts only signals that say this
                    // process or its network is in trouble: slow and throttled attempts. A failure that
                    // belongs to one upstream, such as a name that does not resolve, a refused connection, or
                    // a server error, would otherwise pause the pages whose upstreams do work.
                    builder.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
                    {
                        SamplingDuration = TimeSpan.FromSeconds(10),
                        FailureRatio = 0.2,
                        MinimumThroughput = 3,
                        ShouldHandle = static args => ValueTask.FromResult(
                            CountsTowardCircuitBreaker(args.Outcome.Exception, args.Outcome.Result?.StatusCode))
                    });

                    builder.AddTimeout(RequestTimeout);
                });

        services.AddOutputCache();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(RateLimitPolicy, static httpContext =>
            {
                SampleProxyOptions proxyOptions = httpContext.RequestServices
                    .GetRequiredService<IOptions<SampleProxyOptions>>().Value;

                string client = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(client, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = proxyOptions.PermitLimit,
                    Window = TimeSpan.FromSeconds(proxyOptions.WindowSeconds),
                    QueueLimit = 0
                });
            });
        });

        return services;
    }

    /// <summary>
    ///     Maps the proxy endpoint under the samples' route prefix.
    /// </summary>
    public static WebApplication MapSampleProxy(this WebApplication app)
    {
        app.MapGet($"{SampleRoutes.Prefix}/proxy", ForwardRequest)
            .RequireRateLimiting(RateLimitPolicy)
            .CacheOutput(policy => policy
                .Expire(TimeSpan.FromHours(6))
                .SetVaryByQuery("url", "service", "request", "outputFormat", "typename", "typenames",
                    "srsname", "bbox", "count", "startindex", "layer"));

        return app;
    }

    private static SocketsHttpHandler CreateUpstreamHandler()
    {
        return new SocketsHttpHandler
        {
            // A redirect would take the browser off this host and prove nothing about the address that was checked.
            AllowAutoRedirect = false,
            ConnectCallback = ConnectOutsidePrivateNetworks
        };
    }

    /// <summary>
    ///     Resolves the upstream name here, drops every address in a private range, and connects to the first of the
    ///     rest that answers. Resolving and connecting in one step is what stops a name that passes a public address
    ///     check from later answering with a loopback one.
    /// </summary>
    /// <remarks>
    ///     This callback covers TCP only: the handshake that follows it belongs to the socket handler, so an address
    ///     that accepts a connection and then stalls mid-handshake is not raced against the next one. Doing that here
    ///     would mean duplicating certificate and hostname validation, which is a worse trade than the delay. The delay
    ///     is bounded anyway, because the request timeout ends the attempt and the whole call has a 95 second ceiling.
    /// </remarks>
    private static async ValueTask<Stream> ConnectOutsidePrivateNetworks(SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken);

        IPAddress[] allowed = addresses.Where(address => !IsPrivateAddress(address)).ToArray();

        if (allowed.Length == 0)
        {
            throw new BlockedUpstreamException(
                $"The proxy refuses to reach '{context.DnsEndPoint.Host}', whose addresses are all private.");
        }

        // The default handler tries every resolved address in turn, so a host with several records still answers when
        // one of them is down or has no route. Dropping to the first public address alone would fail it outright, and
        // one address that accepts a connection attempt and then says nothing must not spend the whole budget before
        // the next one is tried, so each address gets its own.
        Exception? lastError = null;

        foreach (IPAddress address in allowed)
        {
            using CancellationTokenSource attempt =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            attempt.CancelAfter(ConnectAttemptTimeout);

            Socket socket = new(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), attempt.Token);

                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The caller gave up, which is not one address failing; stop here rather than trying the rest.
                socket.Dispose();

                throw;
            }
            catch (Exception exception) when (exception is SocketException or OperationCanceledException)
            {
                socket.Dispose();
                lastError = exception;
            }
        }

        throw new HttpRequestException($"The proxy could not connect to '{context.DnsEndPoint.Host}'.", lastError);
    }

    internal static bool IsPrivateAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address)) return true;

        if (address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any)) return true;

        byte[] octets = address.GetAddressBytes();

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            // fe80::/10 link-local together with fec0::/10 deprecated site-local, fc00::/7 unique-local, ff00::/8
            // multicast.
            if ((octets[0] & 0xFE) == 0xFC || (octets[0] & 0xFE) == 0xFE || octets[0] == 0xFF) return true;

            // 64:ff9b::/96 NAT64 and 2002::/16 6to4 carry an IPv4 address that could itself be private.
            bool nat64 = octets[0] == 0x00 && octets[1] == 0x64 && octets[2] == 0xFF && octets[3] == 0x9B;

            if (nat64) return IsPrivateAddress(new IPAddress(octets[12..16]));

            bool sixtoFour = octets[0] == 0x20 && octets[1] == 0x02;

            if (sixtoFour) return IsPrivateAddress(new IPAddress(octets[2..6]));

            return false;
        }

        return octets[0] switch
        {
            0 => true,
            10 => true,
            127 => true,
            169 when octets[1] == 254 => true,
            172 when octets[1] >= 16 && octets[1] <= 31 => true,
            192 when octets[1] == 168 => true,
            100 when octets[1] >= 64 && octets[1] <= 127 => true,
            >= 224 => true,
            _ => address.Equals(WireServerAddress)
        };
    }

    private static async Task<IResult> ForwardRequest(HttpContext context,
        IHttpClientFactory httpClientFactory,
        IMemoryCache memoryCache,
        IOptions<SampleProxyOptions> options,
        ILoggerFactory loggerFactory)
    {
        SampleProxyOptions proxyOptions = options.Value;
        ILogger logger = loggerFactory.CreateLogger(LoggerCategory);
        HttpClient httpClient = httpClientFactory.CreateClient(nameof(ServerProxy));

        Dictionary<string, string> queryDict = context.Request.Query
            .ToDictionary(q => q.Key.ToLowerInvariant(),
                q => q.Value.ToString());

        // get the real url, and remove from query dictionary
        if (!queryDict.Remove("url", out string? urlParam))
        {
            return Microsoft.AspNetCore.Http.Results.BadRequest("Missing 'url' query parameter");
        }

        // Build the target URL
        string targetUrl = urlParam.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? urlParam
            : $"https://{urlParam}";

        if (!targetUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return Microsoft.AspNetCore.Http.Results.Problem("Proxy error: only HTTPS upstreams are allowed.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!Uri.TryCreate(targetUrl, UriKind.Absolute, out Uri? target))
        {
            return Microsoft.AspNetCore.Http.Results.Problem("Proxy error: the 'url' value is not a valid URL.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!target.IsDefaultPort)
        {
            return Microsoft.AspNetCore.Http.Results.Problem(
                "Proxy error: the upstream must use the default HTTPS port.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!IsAllowedHost(target.Host, proxyOptions))
        {
            if (proxyOptions.Enforce)
            {
                logger.LogWarning("Proxy refused the unlisted host {Host}.", target.Host);

                return Microsoft.AspNetCore.Http.Results.Problem(
                    $"Proxy error: '{target.Host}' is not one of the hosts this proxy serves.",
                    statusCode: StatusCodes.Status403Forbidden);
            }

            logger.LogWarning("Proxy would refuse the unlisted host {Host}; Samples:Proxy:Enforce is false.", target.Host);
        }

        // remove arcgis token
        queryDict.Remove("token");

        queryDict.TryGetValue("service", out string? service);

        if (service == "wfs")
        {
            UpdateWfsQuery(queryDict, targetUrl, memoryCache);
        }

        // Build query string
        List<string> queryParams = queryDict
            .Select(q => $"{q.Key}={q.Value}")
            .ToList();

        if (queryParams.Count > 0)
        {
            targetUrl += (targetUrl.Contains('?') ? "&" : "?") + string.Join("&", queryParams);
        }

        // Forward the request
        HttpRequestMessage requestMessage = new(HttpMethod.Get, targetUrl);

        // Copy safe headers
        foreach (KeyValuePair<string, StringValues> header in context.Request.Headers)
        {
            if (header.Key.StartsWith("sec-", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Host", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Origin", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Referer", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("priority", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Cookie", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("User-Agent", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("traceparent", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Accept-Encoding", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Cache-Control", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("Pragma", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                requestMessage.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
            }
            catch
            {
                // Skip headers that can't be added
            }
        }

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(requestMessage,
                HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);

            logger.LogDebug("Proxy {TargetUrl} answered {StatusCode}.", targetUrl, response.StatusCode);

            if ((int)response.StatusCode is >= 300 and < 400)
            {
                return Microsoft.AspNetCore.Http.Results.Problem(
                    "Proxy error: the upstream server answered with a redirect, which the proxy does not follow.",
                    statusCode: StatusCodes.Status502BadGateway);
            }

            if (response.StatusCode != HttpStatusCode.OK)
            {
                return Microsoft.AspNetCore.Http.Results.StatusCode((int)response.StatusCode);
            }

            // The allow list judges the media type alone; a `charset` or other parameter must not sway it, and the
            // relayed value keeps every parameter so a non-UTF-8 body still decodes the way the upstream meant it.
            string mediaType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
            string contentType = response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";

            if (!IsAllowedContentType(mediaType))
            {
                if (proxyOptions.Enforce)
                {
                    logger.LogWarning("Proxy refused the content type {ContentType} from {TargetUrl}.", contentType,
                        targetUrl);

                    return Microsoft.AspNetCore.Http.Results.Problem(
                        $"Proxy error: '{contentType}' is not a type this proxy serves.",
                        statusCode: StatusCodes.Status502BadGateway);
                }

                logger.LogWarning(
                    "Proxy would refuse the content type {ContentType} from {TargetUrl}; " +
                    "Samples:Proxy:Enforce is false.", contentType, targetUrl);
            }

            // The resilience timeouts end when the response headers arrive, so the body needs its own deadline: an
            // upstream that sends headers and then stalls would otherwise hold this request and its buffer open.
            using CancellationTokenSource bodyCancellation =
                CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);

            bodyCancellation.CancelAfter(BodyTimeout);

            await using Stream upstream = await response.Content.ReadAsStreamAsync(bodyCancellation.Token);

            byte[]? body = await ReadBoundedAsync(upstream, MaxResponseBytes, bodyCancellation.Token);

            if (body is null)
            {
                return Microsoft.AspNetCore.Http.Results.Problem(
                    $"Proxy error: the upstream response is larger than {MaxResponseBytes / (1024 * 1024)} MB.",
                    statusCode: StatusCodes.Status502BadGateway);
            }

            ApplyRelayedResponseHeaders(context.Response);

            return Microsoft.AspNetCore.Http.Results.Bytes(body, contentType);
        }
        catch (Exception ex) when (IsBlockedUpstream(ex))
        {
            logger.LogWarning("Proxy refused the upstream address: {Message}", ex.Message);

            return Microsoft.AspNetCore.Http.Results.Problem($"Proxy error: {ex.Message}",
                statusCode: StatusCodes.Status403Forbidden);
        }
        catch (HttpRequestException ex)
        {
            return Microsoft.AspNetCore.Http.Results.Problem($"Proxy error: {ex.Message}", statusCode: 502);
        }
        catch (BrokenCircuitException)
        {
            return Microsoft.AspNetCore.Http.Results.Problem(
                "Proxy error: the upstream server failed repeatedly, so requests are paused.",
                statusCode: 503);
        }
        catch (Exception ex) when (ex is TimeoutRejectedException or OperationCanceledException)
        {
            // Both timeouts arrive here, so the message names no single budget.
            return Microsoft.AspNetCore.Http.Results.Problem(
                "Proxy error: the upstream server did not answer in time.",
                statusCode: 504);
        }
    }

    /// <summary>
    ///     Marks a relayed response as data this origin does not vouch for. <c>nosniff</c> keeps the browser from
    ///     deciding the type, and the sandbox keeps a document the allowed host chose to send, such as an SVG or an XML
    ///     error page, from running script on this origin if someone opens the proxy URL directly.
    /// </summary>
    internal static void ApplyRelayedResponseHeaders(HttpResponse response)
    {
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["Content-Security-Policy"] = "sandbox; default-src 'none'";
        response.Headers["Content-Disposition"] = "inline";
    }

    /// <summary>
    ///     Whether a failure came from refusing the upstream address. The socket layer wraps whatever the connect callback
    ///     throws, so the refusal has to be found in the inner exceptions rather than only at the top.
    /// </summary>
    internal static bool IsBlockedUpstream(Exception? exception)
    {
        return exception switch
        {
            null => false,
            BlockedUpstreamException => true,
            _ => IsBlockedUpstream(exception.InnerException)
        };
    }

    internal static bool IsAllowedHost(string host, SampleProxyOptions options)
    {
        return options.AllowedHosts.Any(allowed => host.Equals(allowed, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     A map request produces JSON, GeoJSON, XML, GML, KML, or an image. A document type is not something a sample
    ///     page needs and is not relayed on this host's origin, because a document is what a browser will run.
    /// </summary>
    /// <remarks>
    ///     SVG stays allowed because a WMS can answer with it and it renders inertly inside an image element. The
    ///     sandbox header this endpoint always sets covers the case where someone opens that SVG directly.
    /// </remarks>
    internal static bool IsAllowedContentType(string contentType)
    {
        if (contentType.Contains("html", StringComparison.OrdinalIgnoreCase)) return false;

        return contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("json", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("xml", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<byte[]?> ReadBoundedAsync(Stream stream, int limit, CancellationToken cancellationToken)
    {
        using MemoryStream buffer = new();
        byte[] chunk = new byte[81920];
        int read;

        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > limit) return null;

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static bool IsRetryable(Exception? exception, HttpStatusCode? statusCode)
    {
        return exception is null
            ? IsTransientStatusCode(statusCode)
            : IsTransientException(exception);
    }

    private static bool CountsTowardCircuitBreaker(Exception? exception, HttpStatusCode? statusCode)
    {
        return exception is TimeoutRejectedException
            || statusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests;
    }

    /// <summary>
    ///     Decides whether a failed proxy attempt is worth repeating. Only a failure that might not recur
    ///     earns a retry: a timeout, a transport error, or a server error or throttling status. A name that
    ///     does not resolve, an address that does not accept connections, and a request the upstream
    ///     rejected as invalid fail the same way every time, so retrying them only delays the error the
    ///     caller needs to see. An address the proxy refuses is in that last group: retrying it would only
    ///     repeat the same DNS answer and the same refusal.
    /// </summary>
    private static bool IsTransientException(Exception exception)
    {
        if (IsBlockedUpstream(exception)) return false;

        return exception switch
        {
            TimeoutRejectedException => true,
            HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError } => false,
            HttpRequestException { InnerException: SocketException { SocketErrorCode: SocketError.HostNotFound } } =>
                false,
            HttpRequestException => true,
            _ => false
        };
    }

    private static bool IsTransientStatusCode(HttpStatusCode? statusCode)
    {
        return statusCode is HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            or HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;
    }

    private static void UpdateWfsQuery(Dictionary<string, string> queryDict, string targetUrl, IMemoryCache memoryCache)
    {
        queryDict.TryGetValue("request", out string? requestType);

        string memoryCacheKey = $"{targetUrl}_{requestType}_OutputFormat";

        if (queryDict.TryGetValue("outputformat", out string? outputFormat))
        {
            memoryCache.Set(memoryCacheKey, outputFormat);
        }
        else if (requestType is not null)
        {
            if (memoryCache.TryGetValue(memoryCacheKey, out string? cachedFormat))
            {
                queryDict["outputformat"] = cachedFormat!;
            }
            else if (requestType.Equals("getfeature", StringComparison.OrdinalIgnoreCase))
            {
                // set feature requests to default to json
                queryDict.TryAdd("outputformat", "json");
            }
        }
    }

    private const string LoggerCategory = "dymaptic.GeoBlazor.Sample.Server.ServerProxy";

    // A dead upstream host must not hold a map page in `loading`. A name that does not resolve now costs a
    // single attempt, and every transient failure is retried twice with a backoff capped at four seconds. The
    // 95 second total sits inside the 100 second HttpClient.Timeout, so even a host that accepts connections
    // and then says nothing ends in this pipeline's own 504.
    private const int RetryAttemptLimit = 2;

    /// <summary>
    ///     The largest upstream response the proxy relays. A map tile or a feature collection sits far below this; the
    ///     cap is there so one request cannot exhaust the host's memory.
    /// </summary>
    private const int MaxResponseBytes = 25 * 1024 * 1024;

    /// <summary>
    ///     Azure's virtual IP for the host agent, which is inside 168.63.129.16 and would otherwise pass every private
    ///     range check.
    /// </summary>
    private static readonly IPAddress WireServerAddress = IPAddress.Parse("168.63.129.16");

    private static readonly TimeSpan BodyTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ConnectAttemptTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan RetryMaxDelay = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(95);


    /// <summary>
    ///     Raised when every address a name resolves to is one the proxy will not connect to. It is its own type so the
    ///     retry policy can tell a refusal, which will never succeed, from a transport failure that might.
    /// </summary>
    internal sealed class BlockedUpstreamException(string message) : Exception(message);
}
