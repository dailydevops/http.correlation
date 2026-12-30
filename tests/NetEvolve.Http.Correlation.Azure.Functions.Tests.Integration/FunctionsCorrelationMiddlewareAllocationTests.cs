namespace NetEvolve.Http.Correlation.Azure.Functions.Tests.Integration;

using System;
using System.Threading.Tasks;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TUnit.Mocks;

public class FunctionsCorrelationMiddlewareAllocationTests : TestBase
{
    [Test]
    public async Task Invoke_WithIncomingHeader_AllocatesOnlyUnavoidableBytes()
    {
        var services = new ServiceCollection().AddLogging();
        _ = services.AddHttpCorrelation();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var context = FunctionContext.Mock();
        _ = context.InvocationId.Returns("inv");
        _ = context.InstanceServices.Returns(scope.ServiceProvider);
        var features = IInvocationFeatures.Mock();
        _ = context.Features.Returns(features);
        var request = new TestHttpRequestData(context);
        request.Headers.Add("X-Correlation-ID", "abc-123");
        SetupHttpRequestFeature(context, features, request);

        var response = new TestHttpResponseData(context);
        var functionContext = context.Object;

        Task Next(FunctionContext ctx)
        {
            _ = response.Headers.Remove("X-Correlation-ID");
            ctx.GetInvocationResult().Value = response;
            return Task.CompletedTask;
        }

        var middleware = new FunctionsCorrelationMiddleware(NullLogger<FunctionsCorrelationMiddleware>.Instance);
        FunctionExecutionDelegate next = Next;

        for (var i = 0; i < 200; i++)
        {
            await middleware.Invoke(functionContext, next).ConfigureAwait(false);
        }

        // Everything completes synchronously, so the whole loop stays on the current thread.
        const int iterations = 1000;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < iterations; i++)
        {
            await middleware.Invoke(functionContext, next).ConfigureAwait(false);
        }

        var perCall = (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;

        // Includes a constant share of the mock infrastructure; measured ~1420 bytes.
        _ = await Assert.That(perCall).IsLessThanOrEqualTo(1500);
    }
}
