namespace NetEvolve.Http.Correlation.AspNetCore;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetEvolve.Http.Correlation.Abstractions;
using static CorrelationConstants;

internal sealed class HttpCorrelationMiddleware
{
    private static readonly string[] _headerNames = [HeaderName1, HeaderName2];

    private readonly ILogger<HttpCorrelationMiddleware> _logger;
    private readonly RequestDelegate _next;

    public HttpCorrelationMiddleware(ILogger<HttpCorrelationMiddleware> logger, RequestDelegate next)
    {
        _logger = logger;
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!GetIdFromHeader(context, out var correlationId, out var usedHeaderName))
        {
            correlationId = GeneratedId(context);
        }

        context.TraceIdentifier = correlationId;

        if (IncludeResponseHeader(context))
        {
            // Static callback with explicit state: no closure and delegate allocation per request.
            context.Response.OnStarting(
                static state =>
                {
                    var (response, headerName, id) = ((HttpResponse, string, string))state;
                    if (!response.Headers.ContainsKey(headerName))
                    {
                        response.Headers.Append(headerName, id);
                    }

                    return Task.CompletedTask;
                },
                (context.Response, usedHeaderName, correlationId)
            );
        }

        var accessor = context.RequestServices.GetService<IHttpCorrelationAccessor>()!;
        accessor.HeaderName = usedHeaderName;

        // Scoped to this asynchronous flow: visible to everything the request awaits, gone once this method returns.
        CorrelationContext.Set(new CorrelationSnapshot(correlationId, usedHeaderName));

        var scopeProperties = new KeyValuePair<string, object>[] { new(usedHeaderName, correlationId) };

        using (_logger.BeginScope(scopeProperties))
        {
            await _next(context).ConfigureAwait(false);
        }
    }

    private static bool IncludeResponseHeader(HttpContext context) =>
        context.RequestServices.GetService<IOptions<HttpCorrelationOptions>>()?.Value.IncludeResponseHeader ?? true;

    private static string GeneratedId(HttpContext context) =>
        context.RequestServices.GetService<IHttpCorrelationIdProvider>()?.GenerateId() ?? context.TraceIdentifier;

    private static bool GetIdFromHeader(HttpContext context, out string correlationId, out string usedHeaderName)
    {
        foreach (var headerName in _headerNames)
        {
            var values = context.Request.Headers[headerName];
            var firstValue = values.Count > 0 ? values[0] : null;
            if (CorrelationIdValidator.IsValid(firstValue))
            {
                correlationId = firstValue;
                usedHeaderName = headerName;
                return true;
            }
        }

        correlationId = string.Empty;
        usedHeaderName = HeaderName1;

        return false;
    }
}
