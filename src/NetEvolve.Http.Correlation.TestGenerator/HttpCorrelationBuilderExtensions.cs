namespace NetEvolve.Http.Correlation.TestGenerator;

using System;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetEvolve.Http.Correlation.Abstractions;

/// <summary>
/// <see cref="IHttpCorrelationBuilder"/> Extensions.
/// </summary>
public static class HttpCorrelationBuilderExtensions
{
    /// <summary>
    /// Adds a <see cref="TestGeneratorCorrelationIdProvider"/>.
    /// </summary>
    /// <param name="builder">The <see cref="IHttpCorrelationBuilder"/> instance.</param>
    /// <param name="generatedTestId">The constant correlation id returned on every call. Defaults to <c>Generated_Test_Id</c>, when <see langword="null"/> or white space.</param>
    /// <returns>The <see cref="IHttpCorrelationBuilder"/> instance.</returns>
    public static IHttpCorrelationBuilder WithTestGenerator(
        this IHttpCorrelationBuilder builder,
        string? generatedTestId = default
    )
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder
            .Services.RemoveAll<IHttpCorrelationIdProvider>()
            .TryAddSingleton<IHttpCorrelationIdProvider>(new TestGeneratorCorrelationIdProvider(generatedTestId));

        return builder;
    }
}
