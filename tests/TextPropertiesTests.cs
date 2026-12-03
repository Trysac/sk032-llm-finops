using FsCheck;
using FsCheck.Xunit;

namespace Trysac.LlmFinops.Tests;

/// <summary>Property-based tests for text normalization and exact decimal cost invariants.</summary>
public class TextPropertiesTests
{
    [Property]
    public bool NormalizedTextIsTrimmedAndLowercase(NonEmptyString raw)
    {
        ArgumentNullException.ThrowIfNull(raw);
        var input = raw.Get;
        if (string.IsNullOrWhiteSpace(input) || input.Length > Text.MaxIdentifierLength)
        {
            return true;
        }

        var normalized = Text.Normalize(input);
        return normalized.Length > 0 &&
               string.Equals(normalized, normalized.Trim(), StringComparison.Ordinal) &&
               string.Equals(normalized, normalized.ToLowerInvariant(), StringComparison.Ordinal);
    }

    [Property]
    public bool CallCostIsDeterministicAndNonNegative(PositiveInt inputTok, PositiveInt outputTok)
    {
        ArgumentNullException.ThrowIfNull(inputTok);
        ArgumentNullException.ThrowIfNull(outputTok);
        var inTokens = (long)Math.Min(inputTok.Get, 1_000_000);
        var outTokens = (long)Math.Min(outputTok.Get, 1_000_000);
        var cached = inTokens / 2;
        var record = new LogRecord(
            "2026-03-01T10:00:00Z",
            "2026-03-01",
            10,
            "gpt-4o",
            "chat",
            inTokens,
            outTokens,
            cached,
            250,
            "p1",
            true,
            1,
            "r1",
            1);
        var price = new ModelPrice("gpt-4o", 2.50m, 10.00m, 1.25m, 0.50m, "2026-03-01");

        var first = FinopsAnalyzer.CalculateCallCost(record, price);
        var second = FinopsAnalyzer.CalculateCallCost(record, price);
        return first >= 0m && first == second;
    }
}
