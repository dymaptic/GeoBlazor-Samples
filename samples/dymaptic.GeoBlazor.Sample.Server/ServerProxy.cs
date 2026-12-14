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
///     <see cref="SampleProxyOptions.AllowedHosts" />, only over HTTPS, only to addresses outside the private ranges,
///     and only for the response types a map request produces.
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
    ///     Resolves the upstream name here, refuses it when every address it holds is private, and connects to the
    ///     address that was checked. Resolving and connecting in one step is what stops a name that passes a public
    ///     address check from later answering with a loopback one.
    /// </summary>
    private static async ValueTask<Stream> ConnectOutsidePrivateNetworks(SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken);

        IPAddress? allowed = addresses.FirstOrDefault(address => !IsPrivateAddress(address));

        if (allowed is null)
        {
            throw new HttpRequestException(
                $"The proxy refuses to reach '{context.DnsEndPoint.Host}', whose addresses are all private.");
        }

        Socket socket = new(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

        try
        {
            await socket.ConnectAsync(new IPEndPoint(allowed, context.DnsEndPoint.Port), cancellationToken);

            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();

            throw;
        }
    }

    private static bool IsPrivateAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address)) return true;

        if (address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any)) return true;

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return address.IsIPv6LinkLocal || (address.GetAddressBytes()[0] & 0xFE) == 0xFC;
        }

        byte[] octets = address.GetAddressBytes();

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
            _ => false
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

            string contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";

            if (!IsAllowedContentType(contentType))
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

            await using Stream upstream = await response.Content.ReadAsStreamAsync(context.RequestAborted);

            byte[]? body = await ReadBoundedAsync(upstream, MaxResponseBytes, context.RequestAborted);

            if (body is null)
            {
                return Microsoft.AspNetCore.Http.Results.Problem(
                    $"Proxy error: the upstream response is larger than {MaxResponseBytes / (1024 * 1024)} MB.",
                    statusCode: StatusCodes.Status502BadGateway);
            }

            context.Response.Headers["X-Content-Type-Options"] = "nosniff";

            return Microsoft.AspNetCore.Http.Results.Bytes(body, contentType);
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

    private static bool IsAllowedHost(string host, SampleProxyOptions options)
    {
        return options.AllowedHosts.Any(allowed => host.Equals(allowed, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     A map request produces JSON, GeoJSON, XML, GML, KML, or an image. Anything else, such as an HTML page, is not
    ///     something a sample page needs and is not relayed on this host's origin.
    /// </summary>
    private static bool IsAllowedContentType(string mediaType)
    {
        return mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            || mediaType.Contains("json", StringComparison.OrdinalIgnoreCase)
            || mediaType.Contains("xml", StringComparison.OrdinalIgnoreCase);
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
    ///     caller needs to see.
    /// </summary>
    private static bool IsTransientException(Exception exception)
    {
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

    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan RetryMaxDelay = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(95);
}
