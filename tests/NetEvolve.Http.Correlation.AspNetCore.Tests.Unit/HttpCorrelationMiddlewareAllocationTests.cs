namespace NetEvolve.Http.Correlation.AspNetCore.Tests.Unit;

using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

public class HttpCorrelationMiddlewareAllocationTests
{
    [Test]
    public async Task InvokeAsync_WithIncomingHeader_AllocatesOnlyUnavoidableBytes()
    {
        var services = new ServiceCollection();
        _ = services.AddHttpCorrelation();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var middleware = new HttpCorrelationMiddleware(NullLogger<HttpCorrelationMiddleware>.Instance, _ =>
            Task.CompletedTask
        );

        const int warmUp = 100;
        const int iterations = 1000;
        var contexts = new DefaultHttpContext[warmUp + iterations];
        for (var i = 0; i < contexts.Length; i++)
        {
            var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            context.Request.Headers["X-Correlation-ID"] = "abc-123";
            _ = context.Response.Headers;
            contexts[i] = context;
        }

        for (var i = 0; i < warmUp; i++)
        {
            await middleware.InvokeAsync(contexts[i]).ConfigureAwait(false);
        }

        // Everything completes synchronously, so the whole loop stays on the current thread.
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = warmUp; i < contexts.Length; i++)
        {
            await middleware.InvokeAsync(contexts[i]).ConfigureAwait(false);
        }

        var perCall = (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;

        // Release measures ~370 bytes; unoptimized builds allocate the async state machine on the heap.
        _ = await Assert.That(perCall).IsLessThanOrEqualTo(400);
    }
}
