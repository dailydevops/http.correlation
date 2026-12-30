namespace NetEvolve.Http.Correlation.AspNetCore.Tests.Integration;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using NetEvolve.Http.Correlation;
using NetEvolve.Http.Correlation.Abstractions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

public class HttpCorrelationMiddlewareTests : TestBase
{
    [Test]
    public async Task UseHttpCorrelation_WithoutGenerator_Expected(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await RunAsync(cancellationToken: cancellationToken).ConfigureAwait(false);

        using (Assert.Multiple())
        {
            _ = await Assert.That(result.Headers.Contains(CorrelationConstants.HeaderName1)).IsTrue();
            var id = result.Headers.GetValues(CorrelationConstants.HeaderName1).First();
            _ = await Assert.That(Guid.TryParseExact(id, "N", out _)).IsTrue();
        }
    }

    [Test]
    public async Task UseHttpCorrelation_ProviderRemoved_FallsBackToTraceIdentifier(
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await RunAsync(
                correlationBuilder: builder => builder.Services.RemoveAll<IHttpCorrelationIdProvider>(),
                requestConfiguration: request => request.HttpContext.TraceIdentifier = "trace-id",
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        _ = await Assert.That(result.Headers.GetValues(CorrelationConstants.HeaderName1).First()).IsEqualTo("trace-id");
    }

    [Test]
    public async Task UseHttpCorrelation_WithGenerator_Expected(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await RunAsync(
                correlationBuilder: builder => builder.WithGuidGenerator(),
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        using (Assert.Multiple())
        {
            _ = await Assert.That(result.Headers.Contains(CorrelationConstants.HeaderName1)).IsTrue();

            var values = result.Headers.GetValues(CorrelationConstants.HeaderName1);
            _ = await Assert.That(values).IsNotEmpty();
            _ = await Assert.That(Guid.TryParse(values.First(), out _)).IsTrue();
        }
    }

    [Test]
    public async Task UseHttpCorrelation_WithGuidV7Generator_Expected(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await RunAsync(
                correlationBuilder: builder => builder.WithGuidV7Generator(),
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);
        using (Assert.Multiple())
        {
            _ = await Assert.That(result.Headers.Contains(CorrelationConstants.HeaderName1)).IsTrue();
            var values = result.Headers.GetValues(CorrelationConstants.HeaderName1);
            _ = await Assert.That(values).IsNotEmpty();
            _ = await Assert.That(Guid.TryParse(values.First(), out _)).IsTrue();
        }
    }

    [Test]
    public async Task UseHttpCorrelation_WithHeaderName1_Expected(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var testCorrelationId = Guid.NewGuid().ToString("N");
        var result = await RunAsync(
                clientConfiguration: client =>
                    client.DefaultRequestHeaders.Add(CorrelationConstants.HeaderName1, testCorrelationId),
                requestPath: InvokePath,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        using (Assert.Multiple())
        {
            _ = await Assert.That(result.Headers.Contains(CorrelationConstants.HeaderName1)).IsTrue();
            _ = await Assert
                .That(result.Headers.GetValues(CorrelationConstants.HeaderName1).FirstOrDefault())
                .IsEqualTo(testCorrelationId);

            var correlationResult = await result
                .Content.ReadAsStringAsync(cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            _ = await Assert.That(correlationResult).IsEqualTo(testCorrelationId);
        }
    }

    [Test]
    public async Task UseHttpCorrelation_WithHeaderName2_Expected(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var testCorrelationId = Guid.NewGuid().ToString("N");
        var result = await RunAsync(
                clientConfiguration: client =>
                    client.DefaultRequestHeaders.Add(CorrelationConstants.HeaderName2, testCorrelationId),
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        using (Assert.Multiple())
        {
            _ = await Assert.That(result.Headers.Contains(CorrelationConstants.HeaderName2)).IsTrue();
            _ = await Assert
                .That(result.Headers.GetValues(CorrelationConstants.HeaderName2).FirstOrDefault())
                .IsEqualTo(testCorrelationId);
        }
    }

    [Test]
    [Arguments(CorrelationConstants.HeaderName1)]
    [Arguments(CorrelationConstants.HeaderName2)]
    public async Task UseHttpCorrelation_LogScope_ContainsUsedHeaderAndCorrelationId(
        string headerName,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var testCorrelationId = Guid.NewGuid().ToString("N");
        using var provider = new ScopeCapturingLoggerProvider();

        _ = await RunAsync(
                serviceBuilder: services => services.AddSingleton<ILoggerProvider>(provider),
                clientConfiguration: client => client.DefaultRequestHeaders.Add(headerName, testCorrelationId),
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        var scope = await Assert.That(provider.Scopes).HasSingleItem();
        _ = await Assert
            .That(scope)
            .IsEquivalentTo(
                new Dictionary<string, object>(StringComparer.Ordinal) { [headerName] = testCorrelationId }
            );
    }

    [Test]
    public async Task UseHttpCorrelation_WithEmptyHeaderName1AndHeaderName2_Expected(
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var testCorrelationId = Guid.NewGuid().ToString("N");
        var result = await RunAsync(
                clientConfiguration: client =>
                    client.DefaultRequestHeaders.Add(CorrelationConstants.HeaderName2, testCorrelationId),
                requestConfiguration: request => request.Headers[CorrelationConstants.HeaderName1] = string.Empty,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        using (Assert.Multiple())
        {
            _ = await Assert.That(result.Headers.Contains(CorrelationConstants.HeaderName1)).IsFalse();
            _ = await Assert.That(result.Headers.Contains(CorrelationConstants.HeaderName2)).IsTrue();
            _ = await Assert
                .That(result.Headers.GetValues(CorrelationConstants.HeaderName2).FirstOrDefault())
                .IsEqualTo(testCorrelationId);
        }
    }

    [Test]
    public async Task UseHttpCorrelation_WithEmptyHeaderName2_Expected(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await RunAsync(
                requestConfiguration: request => request.Headers[CorrelationConstants.HeaderName2] = string.Empty,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        using (Assert.Multiple())
        {
            _ = await Assert.That(result.Headers.Contains(CorrelationConstants.HeaderName2)).IsFalse();
            _ = await Assert.That(result.Headers.Contains(CorrelationConstants.HeaderName1)).IsTrue();
            _ = await Assert
                .That(result.Headers.GetValues(CorrelationConstants.HeaderName1).FirstOrDefault())
                .IsNotNullOrEmpty();
        }
    }

    [Test]
    [Arguments("", "abc")]
    [Arguments("   ", "abc")]
    [Arguments("   ,def", "abc")]
    public async Task UseHttpCorrelation_WithBlankHeaderName1_FallsBackToHeaderName2(
        string headerValues,
        string expected,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await RunAsync(
                requestConfiguration: request =>
                {
                    request.Headers[CorrelationConstants.HeaderName1] = headerValues.Split(',');
                    request.Headers[CorrelationConstants.HeaderName2] = expected;
                },
                requestPath: InvokePath,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        var body = await result.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        _ = await Assert.That(body).IsEqualTo(expected);
    }

    [Test]
    [Arguments("bad\r\nX-Evil: 1")]
    [Arguments("bad\tvalue")]
    [Arguments("bad-ümlaut")]
    [Arguments(null)]
    public async Task UseHttpCorrelation_WithInvalidHeaderValue_GeneratesNewId(
        string? invalidId,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // null stands for an overlong value
        invalidId ??= new string('a', 257);

        var result = await RunAsync(
                requestConfiguration: request => request.Headers[CorrelationConstants.HeaderName1] = invalidId,
                requestPath: InvokePath,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        var body = await result.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        using (Assert.Multiple())
        {
            _ = await Assert.That(body).IsNotEmpty();
            _ = await Assert.That(body).IsNotEqualTo(invalidId);
        }
    }

    [Test]
    public async Task UseHttpCorrelation_WithHeaderValueAtMaxLength_IsAccepted(
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var correlationId = new string('a', 256);
        var result = await RunAsync(
                requestConfiguration: request => request.Headers[CorrelationConstants.HeaderName1] = correlationId,
                requestPath: InvokePath,
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        var body = await result.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        _ = await Assert.That(body).IsEqualTo(correlationId);
    }

    [Test]
    public async Task UseHttpCorrelation_WithDisabledResponseHeader_OmitsHeader(
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await RunAsync(
                serviceBuilder: services =>
                    services.AddHttpCorrelation(options => options.IncludeResponseHeader = false),
                cancellationToken: cancellationToken
            )
            .ConfigureAwait(false);

        _ = await Assert.That(result.Headers.Contains(CorrelationConstants.HeaderName1)).IsFalse();
    }
}
