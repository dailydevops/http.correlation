namespace NetEvolve.Http.Correlation;

using System.Diagnostics.CodeAnalysis;

/// <summary>
/// Validation of correlation IDs received from clients, before they are propagated to logs, responses and
/// outgoing requests.
/// </summary>
internal static class CorrelationIdValidator
{
    /// <summary>
    /// Maximum accepted length of an incoming correlation ID.
    /// </summary>
    public const int MaxLength = 256;

    /// <summary>
    /// Whether the value is not blank, at most <see cref="MaxLength"/> characters long and consists of
    /// printable ASCII characters only.
    /// </summary>
    public static bool IsValid([NotNullWhen(true)] string? correlationId)
    {
        if (string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > MaxLength)
        {
            return false;
        }

        // Plain loop: the generic span helpers allocate in unoptimized builds.
        foreach (var character in correlationId)
        {
            if (character is < ' ' or > '~')
            {
                return false;
            }
        }

        return true;
    }
}
