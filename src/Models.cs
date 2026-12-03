namespace Trysac.LlmFinops;

/// <summary>Represents a single exported LLM usage log entry.</summary>
/// <param name="Timestamp">ISO-8601 timestamp string of the call.</param>
/// <param name="Day">UTC date string in YYYY-MM-DD format.</param>
/// <param name="Hour">UTC hour of the day (0 to 23).</param>
/// <param name="Model">Model identifier used for the call.</param>
/// <param name="Feature">Application feature or workflow name.</param>
/// <param name="InputTokens">Total input tokens billed or processed.</param>
/// <param name="OutputTokens">Total output tokens generated.</param>
/// <param name="CachedTokens">Number of input tokens served from prompt cache.</param>
/// <param name="LatencyMs">End-to-end request latency in milliseconds.</param>
/// <param name="PromptPrefix">Optional prompt prefix identifier or hash.</param>
/// <param name="IsInteractive">Whether the call is interactive user-facing traffic.</param>
/// <param name="Attempt">Attempt number (1 for initial attempt, greater than 1 for retries).</param>
/// <param name="RequestId">Optional logical request identifier to detect duplicate retries.</param>
/// <param name="LineNumber">1-based line number in the source file.</param>
public sealed record LogRecord(
    string Timestamp,
    string Day,
    int Hour,
    string Model,
    string Feature,
    long InputTokens,
    long OutputTokens,
    long CachedTokens,
    long LatencyMs,
    string PromptPrefix,
    bool IsInteractive,
    int Attempt,
    string RequestId,
    int LineNumber);

/// <summary>Represents dated per-million-token pricing for a single LLM model.</summary>
/// <param name="Model">Model name.</param>
/// <param name="InputPerMillion">Cost in USD per 1,000,000 uncached input tokens.</param>
/// <param name="OutputPerMillion">Cost in USD per 1,000,000 output tokens.</param>
/// <param name="CachedInputPerMillion">Cost in USD per 1,000,000 cached input tokens.</param>
/// <param name="BatchDiscountRatio">Fractional discount (0.0 to 1.0) when using batch API.</param>
/// <param name="EffectiveDate">ISO-8601 date (YYYY-MM-DD) when the price row took effect.</param>
public sealed record ModelPrice(
    string Model,
    decimal InputPerMillion,
    decimal OutputPerMillion,
    decimal CachedInputPerMillion,
    decimal BatchDiscountRatio,
    string EffectiveDate);

/// <summary>Holds the user-supplied dated model price table.</summary>
public sealed class PriceTable
{
    /// <summary>Initializes a new instance of the <see cref="PriceTable"/> class.</summary>
    /// <param name="effectiveDate">The canonical effective date of the price table.</param>
    /// <param name="models">Dictionary mapping model names to their pricing definitions.</param>
    public PriceTable(string effectiveDate, IReadOnlyDictionary<string, ModelPrice> models)
    {
        ArgumentNullException.ThrowIfNull(effectiveDate);
        ArgumentNullException.ThrowIfNull(models);
        EffectiveDate = effectiveDate;
        Models = models;
    }

    /// <summary>Gets the effective date of the price table.</summary>
    public string EffectiveDate { get; }

    /// <summary>Gets the model price dictionary keyed by model identifier.</summary>
    public IReadOnlyDictionary<string, ModelPrice> Models { get; }
}

/// <summary>Represents a budget and alert threshold rule for a scope and target.</summary>
/// <param name="Scope">Dimension scope: feature, model, day, or total.</param>
/// <param name="Target">Target identifier within the scope, or * for all.</param>
/// <param name="LimitUsd">Maximum allowed spend in USD.</param>
/// <param name="AlertThresholdRatio">Alert threshold ratio between 0.0 and 1.0.</param>
/// <param name="ProjectedMultiplier">Multiplier applied to current spend to project full-period spend.</param>
public sealed record BudgetRule(
    string Scope,
    string Target,
    decimal LimitUsd,
    decimal AlertThresholdRatio,
    decimal ProjectedMultiplier);

/// <summary>Maps user log field names to canonical LLM FinOps field names.</summary>
public sealed class FieldMapping
{
    /// <summary>Initializes a new instance of the <see cref="FieldMapping"/> class.</summary>
    /// <param name="aliases">Dictionary mapping canonical names to custom source column names.</param>
    public FieldMapping(IReadOnlyDictionary<string, string>? aliases = null)
    {
        Aliases = aliases ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Gets the mapping aliases keyed by canonical field name.</summary>
    public IReadOnlyDictionary<string, string> Aliases { get; }

    /// <summary>Resolves the source column name for a canonical field name.</summary>
    /// <param name="canonicalField">The canonical field name.</param>
    /// <returns>The mapped column name if present; otherwise the canonical field name.</returns>
    public string Resolve(string canonicalField)
    {
        ArgumentNullException.ThrowIfNull(canonicalField);
        return Aliases.TryGetValue(canonicalField, out var mapped) && !string.IsNullOrWhiteSpace(mapped)
            ? mapped
            : canonicalField;
    }
}

/// <summary>Represents a single FinOps diagnostic finding emitted by a rule.</summary>
/// <param name="RuleId">Stable rule identifier (SK032-R01 through SK032-R06).</param>
/// <param name="Severity">Severity level: warning or error.</param>
/// <param name="Subject">Feature, model, or budget scope affected.</param>
/// <param name="Message">Actionable description of the finding.</param>
/// <param name="EstimatedSavingsUsd">Exact decimal estimated savings or budget overage in USD.</param>
/// <param name="LineNumber">1-based source line number associated with the finding.</param>
public sealed record Finding(
    string RuleId,
    string Severity,
    string Subject,
    string Message,
    decimal EstimatedSavingsUsd,
    int LineNumber);

/// <summary>Represents aggregated usage and exact decimal cost for a single grouping key.</summary>
/// <param name="Dimension">Grouping dimension (feature, model, or day).</param>
/// <param name="Key">Grouping key value.</param>
/// <param name="CallCount">Total number of calls in this group.</param>
/// <param name="InputTokens">Total input tokens in this group.</param>
/// <param name="OutputTokens">Total output tokens in this group.</param>
/// <param name="CachedTokens">Total cached input tokens in this group.</param>
/// <param name="CostUsd">Exact decimal cost in USD for this group.</param>
/// <param name="CacheHitRate">Exact decimal cache hit ratio (0.0 to 1.0).</param>
public sealed record CostBreakdown(
    string Dimension,
    string Key,
    int CallCount,
    long InputTokens,
    long OutputTokens,
    long CachedTokens,
    decimal CostUsd,
    decimal CacheHitRate);

/// <summary>Represents what-if scenario simulations in USD using exact decimal arithmetic.</summary>
/// <param name="BaselineCostUsd">Current baseline spend in USD.</param>
/// <param name="WithPromptCacheUsd">Projected spend if repeated prefixes reach 75% cache hit rate.</param>
/// <param name="WithBatchApiUsd">Projected spend if batch candidates use the batch discount.</param>
/// <param name="WithModelFitUsd">Projected spend if oversized models on simple tasks use right-sized models.</param>
/// <param name="EliminatingRetriesUsd">Projected spend if duplicate retry tokens are eliminated.</param>
/// <param name="CombinedOptimizedUsd">Projected spend combining all optimizations.</param>
/// <param name="TotalEstimatedSavingsUsd">Total estimated savings in USD.</param>
public sealed record ScenarioSimulation(
    decimal BaselineCostUsd,
    decimal WithPromptCacheUsd,
    decimal WithBatchApiUsd,
    decimal WithModelFitUsd,
    decimal EliminatingRetriesUsd,
    decimal CombinedOptimizedUsd,
    decimal TotalEstimatedSavingsUsd);

/// <summary>Represents the complete deterministic output of an LLM FinOps analysis run.</summary>
public sealed class AnalysisReport
{
    /// <summary>Initializes a new instance of the <see cref="AnalysisReport"/> class.</summary>
    /// <param name="command">Executed command name (report, savings, or budget).</param>
    /// <param name="groupBy">Grouping dimension (feature, model, or day).</param>
    /// <param name="priceDate">Effective date of the user-provided price table.</param>
    /// <param name="totalCalls">Total log records processed.</param>
    /// <param name="totalCostUsd">Total exact cost in USD.</param>
    /// <param name="overallCacheHitRate">Overall cache hit ratio across all calls.</param>
    /// <param name="breakdown">Ordered cost breakdown rows.</param>
    /// <param name="simulation">Scenario simulation totals.</param>
    /// <param name="findings">Ordered list of rule findings.</param>
    public AnalysisReport(
        string command,
        string groupBy,
        string priceDate,
        int totalCalls,
        decimal totalCostUsd,
        decimal overallCacheHitRate,
        IReadOnlyList<CostBreakdown> breakdown,
        ScenarioSimulation simulation,
        IReadOnlyList<Finding> findings)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(groupBy);
        ArgumentNullException.ThrowIfNull(priceDate);
        ArgumentNullException.ThrowIfNull(breakdown);
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(findings);
        Command = command;
        GroupBy = groupBy;
        PriceDate = priceDate;
        TotalCalls = totalCalls;
        TotalCostUsd = totalCostUsd;
        OverallCacheHitRate = overallCacheHitRate;
        Breakdown = breakdown;
        Simulation = simulation;
        Findings = findings;
    }

    /// <summary>Gets the command name.</summary>
    public string Command { get; }

    /// <summary>Gets the grouping dimension.</summary>
    public string GroupBy { get; }

    /// <summary>Gets the effective date of the price table.</summary>
    public string PriceDate { get; }

    /// <summary>Gets the total call count.</summary>
    public int TotalCalls { get; }

    /// <summary>Gets the total cost in USD.</summary>
    public decimal TotalCostUsd { get; }

    /// <summary>Gets the overall prompt cache hit rate.</summary>
    public decimal OverallCacheHitRate { get; }

    /// <summary>Gets the breakdown rows ordered deterministically.</summary>
    public IReadOnlyList<CostBreakdown> Breakdown { get; }

    /// <summary>Gets the savings scenario simulation.</summary>
    public ScenarioSimulation Simulation { get; }

    /// <summary>Gets the ordered findings.</summary>
    public IReadOnlyList<Finding> Findings { get; }
}
