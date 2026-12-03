namespace Trysac.LlmFinops;

/// <summary>Text normalization helpers for LLM FinOps identifiers.</summary>
public static class Text
{
    /// <summary>Maximum allowed length for a single normalized identifier.</summary>
    public const int MaxIdentifierLength = 4096;

    /// <summary>Trims surrounding whitespace and lower-cases the text using invariant culture.</summary>
    /// <param name="input">The text to normalize.</param>
    /// <returns>The trimmed, lower-cased text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="input"/> is null.</exception>
    /// <exception cref="BlankInputException">Nothing is left after trimming.</exception>
    /// <exception cref="LlmFinopsException"><paramref name="input"/> exceeds <see cref="MaxIdentifierLength"/>.</exception>
    public static string Normalize(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Length > MaxIdentifierLength)
        {
            throw new LlmFinopsException("INPUT_TOO_LARGE", "identifier exceeds maximum allowed length.");
        }

        var trimmed = input.Trim();
        if (trimmed.Length == 0)
        {
            throw new BlankInputException();
        }

        return trimmed.ToLowerInvariant();
    }
}
