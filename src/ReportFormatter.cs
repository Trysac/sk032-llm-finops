using System.Globalization;
using System.Text;

namespace Trysac.LlmFinops;

/// <summary>Deterministic JSON and Markdown formatter for <see cref="AnalysisReport"/>.</summary>
public static class ReportFormatter
{
    /// <summary>Formats an <see cref="AnalysisReport"/> as either deterministic JSON or Markdown with LF line endings.</summary>
    /// <param name="report">The analysis report to format.</param>
    /// <param name="format">Output format: json or md.</param>
    /// <returns>Formatted report text.</returns>
    public static string Format(AnalysisReport report, string format)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(format);

        return format.Trim().ToLowerInvariant() switch
        {
            "json" => FormatJson(report),
            "md" or "markdown" => FormatMarkdown(report),
            _ => throw new LlmFinopsException("INVALID_FORMAT", $"Unsupported output format '{format}'. Expected 'json' or 'md'.")
        };
    }

    /// <summary>Formats an <see cref="AnalysisReport"/> as deterministic JSON using exact decimal strings/numbers.</summary>
    /// <param name="report">The analysis report to serialize.</param>
    /// <returns>Deterministic JSON string.</returns>
    public static string FormatJson(AnalysisReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var sb = new StringBuilder(1024);
        sb.Append("{\n");
        sb.Append("  \"command\": \"").Append(EscapeJson(report.Command)).Append("\",\n");
        sb.Append("  \"group_by\": \"").Append(EscapeJson(report.GroupBy)).Append("\",\n");
        sb.Append("  \"price_date\": \"").Append(EscapeJson(report.PriceDate)).Append("\",\n");
        sb.Append("  \"total_calls\": ").Append(report.TotalCalls.ToString(CultureInfo.InvariantCulture)).Append(",\n");
        sb.Append("  \"total_cost_usd\": ").Append(FinopsAnalyzer.FormatUsd(report.TotalCostUsd)).Append(",\n");
        sb.Append("  \"overall_cache_hit_rate\": ").Append(report.OverallCacheHitRate.ToString("0.0000", CultureInfo.InvariantCulture)).Append(",\n");

        sb.Append("  \"breakdown\": [");
        for (var i = 0; i < report.Breakdown.Count; i++)
        {
            var row = report.Breakdown[i];
            sb.Append(i == 0 ? "\n" : ",\n");
            sb.Append("    {\n");
            sb.Append("      \"dimension\": \"").Append(EscapeJson(row.Dimension)).Append("\",\n");
            sb.Append("      \"key\": \"").Append(EscapeJson(row.Key)).Append("\",\n");
            sb.Append("      \"call_count\": ").Append(row.CallCount.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"input_tokens\": ").Append(row.InputTokens.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"output_tokens\": ").Append(row.OutputTokens.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"cached_tokens\": ").Append(row.CachedTokens.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("      \"cost_usd\": ").Append(FinopsAnalyzer.FormatUsd(row.CostUsd)).Append(",\n");
            sb.Append("      \"cache_hit_rate\": ").Append(row.CacheHitRate.ToString("0.0000", CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("    }");
        }

        if (report.Breakdown.Count > 0)
        {
            sb.Append('\n').Append("  ");
        }

        sb.Append("],\n");

        var sim = report.Simulation;
        sb.Append("  \"simulation\": {\n");
        sb.Append("    \"baseline_cost_usd\": ").Append(FinopsAnalyzer.FormatUsd(sim.BaselineCostUsd)).Append(",\n");
        sb.Append("    \"with_prompt_cache_usd\": ").Append(FinopsAnalyzer.FormatUsd(sim.WithPromptCacheUsd)).Append(",\n");
        sb.Append("    \"with_batch_api_usd\": ").Append(FinopsAnalyzer.FormatUsd(sim.WithBatchApiUsd)).Append(",\n");
        sb.Append("    \"with_model_fit_usd\": ").Append(FinopsAnalyzer.FormatUsd(sim.WithModelFitUsd)).Append(",\n");
        sb.Append("    \"eliminating_retries_usd\": ").Append(FinopsAnalyzer.FormatUsd(sim.EliminatingRetriesUsd)).Append(",\n");
        sb.Append("    \"combined_optimized_usd\": ").Append(FinopsAnalyzer.FormatUsd(sim.CombinedOptimizedUsd)).Append(",\n");
        sb.Append("    \"total_estimated_savings_usd\": ").Append(FinopsAnalyzer.FormatUsd(sim.TotalEstimatedSavingsUsd)).Append('\n');
        sb.Append("  },\n");

        sb.Append("  \"findings\": [");
        for (var i = 0; i < report.Findings.Count; i++)
        {
            var f = report.Findings[i];
            sb.Append(i == 0 ? "\n" : ",\n");
            sb.Append("    {\n");
            sb.Append("      \"rule_id\": \"").Append(EscapeJson(f.RuleId)).Append("\",\n");
            sb.Append("      \"severity\": \"").Append(EscapeJson(f.Severity)).Append("\",\n");
            sb.Append("      \"subject\": \"").Append(EscapeJson(f.Subject)).Append("\",\n");
            sb.Append("      \"message\": \"").Append(EscapeJson(f.Message)).Append("\",\n");
            sb.Append("      \"estimated_savings_usd\": ").Append(FinopsAnalyzer.FormatUsd(f.EstimatedSavingsUsd)).Append(",\n");
            sb.Append("      \"line_number\": ").Append(f.LineNumber.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("    }");
        }

        if (report.Findings.Count > 0)
        {
            sb.Append('\n').Append("  ");
        }

        sb.Append("]\n}\n");
        return sb.ToString();
    }

    /// <summary>Formats an <see cref="AnalysisReport"/> as deterministic Markdown.</summary>
    /// <param name="report">The analysis report to format.</param>
    /// <returns>Markdown text.</returns>
    public static string FormatMarkdown(AnalysisReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var sb = new StringBuilder(1024);
        sb.Append("# LLM FinOps Report (").Append(report.Command).Append(")\n\n");
        sb.Append("- Price table effective date: `").Append(report.PriceDate).Append("`\n");
        sb.Append("- Total calls: `").Append(report.TotalCalls.ToString(CultureInfo.InvariantCulture)).Append("`\n");
        sb.Append("- Total cost (USD): `").Append(FinopsAnalyzer.FormatUsd(report.TotalCostUsd)).Append("`\n");
        sb.Append("- Overall cache hit rate: `").Append(report.OverallCacheHitRate.ToString("0.0000", CultureInfo.InvariantCulture)).Append("`\n\n");

        sb.Append("## Cost Breakdown by `").Append(report.GroupBy).Append("`\n\n");
        sb.Append("| Key | Calls | Input Tokens | Output Tokens | Cached Tokens | Cache Hit Rate | Cost (USD) |\n");
        sb.Append("|---|---:|---:|---:|---:|---:|---:|\n");
        foreach (var row in report.Breakdown)
        {
            sb.Append("| ").Append(row.Key)
              .Append(" | ").Append(row.CallCount.ToString(CultureInfo.InvariantCulture))
              .Append(" | ").Append(row.InputTokens.ToString(CultureInfo.InvariantCulture))
              .Append(" | ").Append(row.OutputTokens.ToString(CultureInfo.InvariantCulture))
              .Append(" | ").Append(row.CachedTokens.ToString(CultureInfo.InvariantCulture))
              .Append(" | ").Append(row.CacheHitRate.ToString("0.0000", CultureInfo.InvariantCulture))
              .Append(" | ").Append(FinopsAnalyzer.FormatUsd(row.CostUsd))
              .Append(" |\n");
        }

        sb.Append("\n## Scenario Simulation\n\n");
        sb.Append("- Baseline cost (USD): `").Append(FinopsAnalyzer.FormatUsd(report.Simulation.BaselineCostUsd)).Append("`\n");
        sb.Append("- With prompt cache (USD): `").Append(FinopsAnalyzer.FormatUsd(report.Simulation.WithPromptCacheUsd)).Append("`\n");
        sb.Append("- With batch API (USD): `").Append(FinopsAnalyzer.FormatUsd(report.Simulation.WithBatchApiUsd)).Append("`\n");
        sb.Append("- With model fit (USD): `").Append(FinopsAnalyzer.FormatUsd(report.Simulation.WithModelFitUsd)).Append("`\n");
        sb.Append("- Eliminating retries (USD): `").Append(FinopsAnalyzer.FormatUsd(report.Simulation.EliminatingRetriesUsd)).Append("`\n");
        sb.Append("- Combined optimized (USD): `").Append(FinopsAnalyzer.FormatUsd(report.Simulation.CombinedOptimizedUsd)).Append("`\n");
        sb.Append("- Total estimated savings (USD): `").Append(FinopsAnalyzer.FormatUsd(report.Simulation.TotalEstimatedSavingsUsd)).Append("`\n\n");

        sb.Append("## Findings\n\n");
        if (report.Findings.Count == 0)
        {
            sb.Append("No findings.\n");
        }
        else
        {
            foreach (var f in report.Findings)
            {
                sb.Append("- `").Append(f.RuleId).Append("` [").Append(f.Severity).Append("] (")
                  .Append(f.Subject).Append(", line ").Append(f.LineNumber.ToString(CultureInfo.InvariantCulture))
                  .Append("): ").Append(f.Message).Append(" (impact `").Append(FinopsAnalyzer.FormatUsd(f.EstimatedSavingsUsd)).Append(" USD`)\n");
            }
        }

        return sb.ToString();
    }

    private static string EscapeJson(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);
    }
}
