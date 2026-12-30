namespace NetEvolve.Http.Correlation.Azure.Functions.Tests.Integration;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using NetEvolve.Http.Correlation;
using NetEvolve.Http.Correlation.Abstractions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

public class FunctionsCorrelationMiddlewareTests : TestBase
{
    [Test]
    public async Task Invoke_WithNullContext_ThrowsArgumentNullException()
    {
        // Arrange
        var provider = new ServiceCollection().AddLogging().AddHttpCorrelation().Services.BuildServiceProvider();
        // Arrange
        await using (provider.ConfigureAwait(false))
        {
            var middleware = new FunctionsCorrelationMiddleware(
                provider.GetRequiredService<ILogger<FunctionsCorrelationMiddleware>>()
            );

            FunctionContext context = null!;

            // Act / Assert
            _ = await Assert
                .That(async () => await middleware.Invoke(context, _ => Task.CompletedTask).ConfigureAwait(false))
                .Throws<ArgumentNullException>()
                .WithParameterName("context");
        }
    }

    [Test]
    public async Task UseHttpCorrelation_WithNonHttpFunction_CallsNext()
    {
        // Arrange / Act — no requestSetup means GetHttpRequestDataAsync() returns null → passes through
        var result = await RunAsync().ConfigureAwait(false);

        // Assert
        _ = await Assert.That(result.NextCalled).IsTrue();
    }

    [Test]
    public async Task UseHttpCorrelation_WithNonHttpFunction_WithGenerator_CallsNext()
    {
        // Arrange / Act
        var result = await RunAsync(correlationBuilder: b => b.WithGuidGenerator()).ConfigureAwait(false);

        // Assert
        _ = await Assert.That(result.NextCalled).IsTrue();
    }

    [Test]
    public async Task UseHttpCorrelation_WithHttpResponse_AddsCorrelationHeader()
    {
        // Arrange
        var testCorrelationId = Guid.NewGuid().ToString("N");

        // Act
        var result = await RunAsync(requestSetup: req =>
                req.Headers.Add(CorrelationConstants.HeaderName2, testCorrelationId)
            )
            .ConfigureAwait(false);

        // Assert
        var values = result.Response!.Headers.GetValues(CorrelationConstants.HeaderName2);
        _ = await Assert.That(values).IsEquivalentTo([testCorrelationId]);
    }

    [Test]
    public async Task UseHttpCorrelation_WithMultiOutputBinding_AddsCorrelationHeader()
    {
        // Arrange
        var testCorrelationId = Guid.NewGuid().ToString("N");

        // Act
        var result = await RunAsync(
                requestSetup: req => req.Headers.Add(CorrelationConstants.HeaderName1, testCorrelationId),
                multiOutput: true
            )
            .ConfigureAwait(false);

        // Assert
        var values = result.Response!.Headers.GetValues(CorrelationConstants.HeaderName1);
        _ = await Assert.That(values).IsEquivalentTo([testCorrelationId]);
    }

    [Test]
    public async Task UseHttpCorrelation_WithExistingResponseHeader_DoesNotOverwrite()
    {
        // Arrange
        var testCorrelationId = Guid.NewGuid().ToString("N");

        // Act
        var result = await RunAsync(
                requestSetup: req => req.Headers.Add(CorrelationConstants.HeaderName1, testCorrelationId),
                responseSetup: res => res.Headers.Add(CorrelationConstants.HeaderName1, "preset")
            )
            .ConfigureAwait(false);

        // Assert
        var values = result.Response!.Headers.GetValues(CorrelationConstants.HeaderName1);
        _ = await Assert.That(values).IsEquivalentTo(["preset"]);
    }

    [Test]
    public async Task UseHttpCorrelation_WithHeaderName1_Expected()
    {
        // Arrange
        var testCorrelationId = Guid.NewGuid().ToString("N");

        // Act
        var result = await RunAsync(requestSetup: req =>
                req.Headers.Add(CorrelationConstants.HeaderName1, testCorrelationId)
            )
            .ConfigureAwait(false);

        // Assert
        using (Assert.Multiple())
        {
            _ = await Assert.That(result.NextCalled).IsTrue();
            _ = await Assert.That(result.CorrelationId).IsEqualTo(testCorrelationId);
            _ = await Assert.That(result.HeaderName).IsEqualTo(CorrelationConstants.HeaderName1);
        }
    }

    [Test]
    public async Task UseHttpCorrelation_WithHeaderName2_Expected()
    {
        // Arrange
        var testCorrelationId = Guid.NewGuid().ToString("N");

        // Act
        var result = await RunAsync(requestSetup: req =>
                req.Headers.Add(CorrelationConstants.HeaderName2, testCorrelationId)
            )
            .ConfigureAwait(false);

        // Assert
        using (Assert.Multiple())
        {
            _ = await Assert.That(result.NextCalled).IsTrue();
            _ = await Assert.That(result.CorrelationId).IsEqualTo(testCorrelationId);
            _ = await Assert.That(result.HeaderName).IsEqualTo(CorrelationConstants.HeaderName2);
        }
    }

    [Test]
    public async Task UseHttpCorrelation_WithHeaderName1_WhitespaceValue_FallsBackToHeaderName2()
    {
        // Arrange
        var testCorrelationId = Guid.NewGuid().ToString("N");

        // Act — HeaderName1 present but blank is treated as absent; HeaderName2 wins
        var result = await RunAsync(requestSetup: req =>
            {
                req.Headers.Add(CorrelationConstants.HeaderName1, "   ");
                req.Headers.Add(CorrelationConstants.HeaderName2, testCorrelationId);
            })
            .ConfigureAwait(false);

        // Assert
        using (Assert.Multiple())
        {
            _ = await Assert.That(result.NextCalled).IsTrue();
            _ = await Assert.That(result.CorrelationId).IsEqualTo(testCorrelationId);
            _ = await Assert.That(result.HeaderName).IsEqualTo(CorrelationConstants.HeaderName2);
        }
    }

    [Test]
    public async Task UseHttpCorrelation_WithHeaderName2_WhitespaceValue_GeneratesId()
    {
        // Arrange / Act — both headers present but blank are treated as absent
        var result = await RunAsync(requestSetup: req =>
            {
                req.Headers.Add(CorrelationConstants.HeaderName1, "   ");
                req.Headers.Add(CorrelationConstants.HeaderName2, "   ");
            })
            .ConfigureAwait(false);

        // Assert
        using (Assert.Multiple())
        {
            _ = await Assert.That(result.NextCalled).IsTrue();
            _ = await Assert.That(Guid.TryParseExact(result.CorrelationId, "N", out _)).IsTrue();
            _ = await Assert.That(result.HeaderName).IsEqualTo(CorrelationConstants.HeaderName1);
        }
    }

    [Test]
    public async Task UseHttpCorrelation_WithoutGenerator_GeneratesGuid()
    {
        // Arrange / Act — no correlation header, no generator → default GUID provider
        var result = await RunAsync(requestSetup: _ => { }).ConfigureAwait(false);

        // Assert
        using (Assert.Multiple())
        {
            _ = await Assert.That(result.NextCalled).IsTrue();
            _ = await Assert.That(Guid.TryParseExact(result.CorrelationId, "N", out _)).IsTrue();
        }
    }

    [Test]
    public async Task UseHttpCorrelation_ProviderRemoved_FallsBackToInvocationId()
    {
        var result = await RunAsync(
                correlationBuilder: b => b.Services.RemoveAll<IHttpCorrelationIdProvider>(),
                requestSetup: _ => { }
            )
            .ConfigureAwait(false);

        _ = await Assert.That(result.CorrelationId).IsEqualTo("test-invocation-id");
    }

    [Test]
    public async Task UseHttpCorrelation_WithGenerator_GeneratesId()
    {
        // Arrange / Act — no correlation header, but generator registered → uses generated ID
        var result = await RunAsync(correlationBuilder: b => b.WithGuidGenerator(), requestSetup: _ => { })
            .ConfigureAwait(false);

        // Assert
        using (Assert.Multiple())
        {
            _ = await Assert.That(result.NextCalled).IsTrue();
            _ = await Assert.That(result.CorrelationId).IsNotEmpty();
            _ = await Assert.That(Guid.TryParse(result.CorrelationId, out _)).IsTrue();
        }
    }

    [Test]
    public async Task UseHttpCorrelation_WithGuidV7Generator_GeneratesId()
    {
        // Arrange / Act
        var result = await RunAsync(correlationBuilder: b => b.WithGuidV7Generator(), requestSetup: _ => { })
            .ConfigureAwait(false);

        // Assert
        using (Assert.Multiple())
        {
            _ = await Assert.That(result.NextCalled).IsTrue();
            _ = await Assert.That(result.CorrelationId).IsNotEmpty();
            _ = await Assert.That(Guid.TryParse(result.CorrelationId, out _)).IsTrue();
        }
    }

    [Test]
    [Arguments(CorrelationConstants.HeaderName1)]
    [Arguments(CorrelationConstants.HeaderName2)]
    public async Task UseHttpCorrelation_LogScope_ContainsUsedHeaderAndCorrelationId(string headerName)
    {
        // Arrange
        var testCorrelationId = Guid.NewGuid().ToString("N");
        using var provider = new ScopeCapturingLoggerProvider();

        // Act
        _ = await RunAsync(
                serviceBuilder: services => services.AddSingleton<ILoggerProvider>(provider),
                requestSetup: req => req.Headers.Add(headerName, testCorrelationId)
            )
            .ConfigureAwait(false);

        // Assert
        var scope = await Assert.That(provider.Scopes).HasSingleItem();
        _ = await Assert
            .That(scope)
            .IsEquivalentTo(
                new Dictionary<string, object>(StringComparer.Ordinal) { [headerName] = testCorrelationId }
            );
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("   ,def")]
    public async Task UseHttpCorrelation_WithBlankHeaderName1_FallsBackToHeaderName2(string headerValues)
    {
        var result = await RunAsync(requestSetup: req =>
            {
                req.Headers.Add(CorrelationConstants.HeaderName1, headerValues.Split(','));
                req.Headers.Add(CorrelationConstants.HeaderName2, "abc");
            })
            .ConfigureAwait(false);

        using (Assert.Multiple())
        {
            _ = await Assert.That(result.CorrelationId).IsEqualTo("abc");
            _ = await Assert.That(result.HeaderName).IsEqualTo(CorrelationConstants.HeaderName2);
        }
    }

    [Test]
    [Arguments("bad\u007Fvalue")]
    [Arguments("bad\tvalue")]
    [Arguments("bad-ümlaut")]
    [Arguments(null)]
    public async Task UseHttpCorrelation_WithInvalidHeaderValue_GeneratesNewId(string? invalidId)
    {
        // null stands for an overlong value
        invalidId ??= new string('a', 257);

        var result = await RunAsync(requestSetup: req => req.Headers.Add(CorrelationConstants.HeaderName1, invalidId))
            .ConfigureAwait(false);

        _ = await Assert.That(result.CorrelationId).IsNotEqualTo(invalidId);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task UseHttpCorrelation_WithDisabledResponseHeader_OmitsHeader(bool multiOutput)
    {
        var result = await RunAsync(
                serviceBuilder: services =>
                    services.AddHttpCorrelation(options => options.IncludeResponseHeader = false),
                requestSetup: req => req.Headers.Add(CorrelationConstants.HeaderName1, "abc"),
                multiOutput: multiOutput
            )
            .ConfigureAwait(false);

        using (Assert.Multiple())
        {
            _ = await Assert.That(result.CorrelationId).IsEqualTo("abc");
            _ = await Assert.That(result.Response!.Headers.Contains(CorrelationConstants.HeaderName1)).IsFalse();
        }
    }
}
