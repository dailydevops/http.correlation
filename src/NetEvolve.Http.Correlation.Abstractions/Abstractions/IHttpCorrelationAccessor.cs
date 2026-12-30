namespace NetEvolve.Http.Correlation.Abstractions;

using Microsoft.AspNetCore.Http;

/// <summary>
/// Provides access to the current correlation id and the header name it was taken from.
/// </summary>
public interface IHttpCorrelationAccessor
{
    /// <summary>
    /// Gets the current Correlation Id from the <see cref="HttpContext"/>.
    /// </summary>
    string CorrelationId { get; internal set; }

    /// <summary>
    /// Gets the header name, which is used.
    /// </summary>
    string HeaderName { get; internal set; }
}
