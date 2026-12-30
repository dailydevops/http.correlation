namespace NetEvolve.Http.Correlation.Azure.Functions;

using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetEvolve.Http.Correlation.Abstractions;
using NetEvolve.Http.Correlation.Generators;

/// <summary>
/// <see cref="IServiceCollection"/> Extensions for <see cref="FunctionsCorrelationMiddleware"/>.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Enables the Http Correlation services, with a GUID based <see cref="IHttpCorrelationIdProvider"/> as default.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> instance.</param>
    /// <returns>An <see cref="IHttpCorrelationBuilder"/> instance.</returns>
    public static IHttpCorrelationBuilder AddHttpCorrelation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services
            .AddScoped<IHttpCorrelationAccessor>(sp => sp.GetRequiredService<FunctionsCorrelationAccessor>())
            .TryAddScoped<FunctionsCorrelationAccessor>();

        services.TryAddSingleton<IHttpCorrelationIdProvider, GuidCorrelationIdProvider>();

        return new HttpCorrelationBuilder(services);
    }

    /// <summary>
    /// Enables the Http Correlation services and configures their options.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> instance.</param>
    /// <param name="configure">Configures the <see cref="HttpCorrelationOptions"/>.</param>
    /// <returns>An <see cref="IHttpCorrelationBuilder"/> instance.</returns>
    public static IHttpCorrelationBuilder AddHttpCorrelation(
        this IServiceCollection services,
        Action<HttpCorrelationOptions> configure
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        _ = services.Configure(configure);

        return services.AddHttpCorrelation();
    }
}
