using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Primitives;
using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;
using System.Net;
using System.Net.Sockets;


namespace dymaptic.GeoBlazor.Sample.WebApp;

public static class ServerProxy
{
    public static void AddProxyHttpClient(this IServiceCollection services)
    {
#pragma warning disable EXTEXP0001
        services.AddHttpClient(nameof(ServerProxy))
            .RemoveAllResilienceHandlers()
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
    }

    public static void MapProxies(this WebApplication app)
    {
        app.MapGet("/proxy", ForwardRequest)
            .CacheOutput(policy => policy
                .Expire(TimeSpan.FromHours(6))
                .SetVaryByQuery("url", "service", "request", "outputFormat", "typename", "typenames",
                    "srsname", "bbox", "count", "startindex", "layer"));
    }

    private static async Task<IResult> ForwardRequest(HttpContext context,
        IHttpClientFactory httpClientFactory, IMemoryCache memoryCache, ILogger<Program> logger)
    {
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
        string targetUrl = urlParam.StartsWith("http") ? urlParam : $"https://{urlParam}";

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
            HttpResponseMessage response = await httpClient.SendAsync(requestMessage);

            logger.LogInformation("""
                                  Proxy Response to {TargetUrl}: 
                                  - Status Code: {StatusCode}
                                  - Request Headers:
                                      {RequestHeaders}
                                  - Response Headers:
                                      {ResponseHeaders} 
                                  """,
                targetUrl, response.StatusCode,
                string.Join($"{Environment.NewLine}    ",
                    requestMessage.Headers.Select(h => $"{h.Key}: {string.Join(", ", h.Value)}")),
                string.Join($"{Environment.NewLine}    ",
                    response.Headers.Select(h => $"{h.Key}: {string.Join(", ", h.Value)}")));

            if (response.StatusCode != HttpStatusCode.OK)
            {
                return Microsoft.AspNetCore.Http.Results.StatusCode((int)response.StatusCode);
            }

            byte[] content2 = await response.Content.ReadAsByteArrayAsync();
            string contentType = response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";

            return Microsoft.AspNetCore.Http.Results.Bytes(content2, contentType);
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

    // A dead upstream host must not hold a map page in `loading`. A name that does not resolve now costs a
    // single attempt, and every transient failure is retried twice with a backoff capped at four seconds. The
    // 95 second total sits inside the 100 second HttpClient.Timeout, so even a host that accepts connections
    // and then says nothing ends in this pipeline's own 504.
    private const int RetryAttemptLimit = 2;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan RetryMaxDelay = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(95);
}