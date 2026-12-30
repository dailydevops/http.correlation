namespace NetEvolve.Http.Correlation.Abstractions;

/// <summary>
/// Options of the Http Correlation middlewares.
/// </summary>
public sealed class HttpCorrelationOptions
{
    /// <summary>
    /// Gets or sets whether the correlation ID is added to the response headers. Default is <see langword="true"/>.
    /// </summary>
    public bool IncludeResponseHeader { get; set; } = true;
}
