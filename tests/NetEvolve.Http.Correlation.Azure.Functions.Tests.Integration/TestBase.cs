namespace NetEvolve.Http.Correlation.Azure.Functions.Tests.Integration;

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NetEvolve.Http.Correlation.Abstractions;
using TUnit.Mocks;

/// <summary>
/// Test infrastructure for <see cref="FunctionsCorrelationMiddleware"/> integration tests.
/// </summary>
public abstract class TestBase
{
    /// <summary>
    /// Invokes the middleware with the given configuration and returns the captured results.
    /// </summary>
    protected static async ValueTask<TestRunResult> RunAsync(
        Action<IHttpCorrelationBuilder>? correlationBuilder = null,
        Action<IServiceCollection>? serviceBuilder = null,
        Action<TestHttpRequestData>? requestSetup = null,
        Action<HttpResponseData>? responseSetup = null,
        bool multiOutput = false
    )
    {
        var services = new ServiceCollection().AddLogging();
        serviceBuilder?.Invoke(services);

        var builder = services.AddHttpCorrelation();
        correlationBuilder?.Invoke(builder);

        var serviceProvider = services.BuildServiceProvider();
        await using (serviceProvider.ConfigureAwait(false))
        {
            var context = FunctionContext.Mock();
            _ = context.InvocationId.Returns("test-invocation-id");

            var scope = serviceProvider.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                _ = context.InstanceServices.Returns(scope.ServiceProvider);

                SetupFeatures(context, requestSetup);

                var middleware = new FunctionsCorrelationMiddleware(
                    scope.ServiceProvider.GetRequiredService<ILogger<FunctionsCorrelationMiddleware>>()
                );

                var nextCalled = false;
                HttpResponseData? response = null;

                await middleware.Invoke(context, next).ConfigureAwait(false);

                var functionsAccessor = scope.ServiceProvider.GetRequiredService<FunctionsCorrelationAccessor>();

                return new TestRunResult(
                    nextCalled,
                    functionsAccessor.CorrelationId,
                    functionsAccessor.HeaderName,
                    response
                );

                Task next(FunctionContext ctx)
                {
                    nextCalled = true;
                    if (requestSetup is not null)
                    {
                        // The function's HTTP response, which the middleware decorates with the correlation header.
                        response = new TestHttpResponseData(ctx);
                        responseSetup?.Invoke(response);
                        SetResult(ctx, response, multiOutput);
                    }

                    return Task.CompletedTask;
                }
            }
        }
    }

    private sealed record MultiOutput(HttpResponseData HttpResponse);

    private static void SetResult(FunctionContext context, HttpResponseData response, bool multiOutput)
    {
        if (!multiOutput)
        {
            context.GetInvocationResult().Value = response;
            return;
        }

        // Mirrors the worker: the result is the POCO, its HTTP property is exposed as output binding.
        context.GetInvocationResult().Value = new MultiOutput(response);
        context.GetOutputBindings<HttpResponseData>().Single().Value = response;
    }

    private static void SetupHttpOutputBinding(Mock<FunctionContext> context)
    {
        var binding = BindingMetadata.Mock();
        _ = binding.Type.Returns("http");

        var definition = FunctionDefinition.Mock();
        _ = definition.OutputBindings.Returns(
            ImmutableDictionary<string, BindingMetadata>.Empty.Add("HttpResponse", binding.Object)
        );
        _ = context.FunctionDefinition.Returns(definition.Object);
    }

    private static void SetupFeatures(Mock<FunctionContext> context, Action<TestHttpRequestData>? requestSetup)
    {
        // Always required: FunctionContextHttpRequestExtensions.GetHttpRequestDataAsync() dereferences
        // context.Features directly (no null-check), so an unconfigured (null) Features property throws
        // even when there is no HTTP request to set up.
        //
        // Requires TUnit.Mocks >= 1.63.0: the middleware always calls context.GetInvocationResult(), which
        // internally requests the *internal* Worker type IFunctionBindingsFeature via Get<T>(). Only from
        // 1.63.0 on does the generated mock auto-stub a T this assembly cannot name; on 1.62.0 the call
        // returns null and GetRequired<T>() throws "No feature is registered with the type ...".
        var features = IInvocationFeatures.Mock();
        _ = context.Features.Returns(features);

        if (requestSetup is not null)
        {
            var requestData = new TestHttpRequestData(context);
            requestSetup(requestData);
            SetupHttpRequestFeature(context, features, requestData);
        }
    }

    // The feature collection must stay typed as Mock<IInvocationFeatures>, not IInvocationFeatures: on the
    // interface type, Get<T>() is the real method returning T, so there is nothing to chain .Returns() onto.
    private protected static void SetupHttpRequestFeature(
        Mock<FunctionContext> context,
        Mock<IInvocationFeatures> features,
        TestHttpRequestData requestData
    )
    {
        var httpRequestDataFeature = IHttpRequestDataFeature.Mock();

#pragma warning disable CA2012 // TUnit.Mocks fluent setup: ValueTask is intercepted by the mock proxy, not awaited here
        // context.Object: a single implicit conversion to Arg<FunctionContext> is allowed, but chaining
        // Mock<FunctionContext> -> FunctionContext -> Arg<FunctionContext> is two, which C# won't apply implicitly.
        _ = httpRequestDataFeature.GetHttpRequestDataAsync(context.Object).Returns(requestData);
#pragma warning restore CA2012

        _ = features.Get<IHttpRequestDataFeature>().Returns(httpRequestDataFeature);
        // Every HTTP triggered function has an "http" output binding.
        SetupHttpOutputBinding(context);
    }
}
