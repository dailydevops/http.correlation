namespace NetEvolve.Http.Correlation.AspNetCore;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NetEvolve.Http.Correlation.Abstractions;
using static CorrelationConstants;

internal sealed class HttpCorrelationMiddleware
{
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

        context.Response.OnStarting(() =>
        {
            if (!context.Response.Headers.ContainsKey(usedHeaderName))
            {
                context.Response.Headers.Append(usedHeaderName, correlationId);
            }

            return Task.CompletedTask;
        });

        var accessor = context.RequestServices.GetService<IHttpCorrelationAccessor>()!;
        accessor.HeaderName = usedHeaderName;

        // Scoped to this asynchronous flow: visible to everything the request awaits, gone once this method returns.
        CorrelationContext.Set(new CorrelationSnapshot(correlationId, usedHeaderName));

        var scopeProperties = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            { usedHeaderName, correlationId },
        };

        using (_logger.BeginScope(scopeProperties))
        {
            await _next(context).ConfigureAwait(false);
        }
    }

    private static string GeneratedId(HttpContext context) =>
        context.RequestServices.GetService<IHttpCorrelationIdProvider>()?.GenerateId() ?? context.TraceIdentifier;

    private static bool GetIdFromHeader(HttpContext context, out string correlationId, out string usedHeaderName)
    {
        foreach (var headerName in (string[])[HeaderName1, HeaderName2])
        {
            var firstValue = context.Request.Headers[headerName].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(firstValue))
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
