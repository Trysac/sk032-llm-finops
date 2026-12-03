using System.Globalization;

namespace Trysac.LlmFinops;

/// <summary>Core LLM FinOps analysis engine implementing exact decimal cost computation and rules SK032-R01 through SK032-R06.</summary>
public static class FinopsAnalyzer
{
    private const decimal OneMillion = 1_000_000m;

    /// <summary>Calculates the exact decimal cost in USD for a single log record using its model price.</summary>
    /// <param name="record">The usage log entry.</param>
    /// <param name="price">The model pricing definition.</param>
    /// <returns>Exact cost in USD rounded to 6 decimal places using <see cref="MidpointRounding.ToEven"/>.</returns>
    public static decimal CalculateCallCost(LogRecord record, ModelPrice price)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(price);

        var uncachedInput = Math.Max(0L, record.InputTokens - record.CachedTokens);
        var inputCost = (uncachedInput * price.InputPerMillion) / OneMillion;
        var cachedCost = (record.CachedTokens * price.CachedInputPerMillion) / OneMillion;
        var outputCost = (record.OutputTokens * price.OutputPerMillion) / OneMillion;
        return RoundUsd(inputCost + cachedCost + outputCost);
    }

    /// <summary>Runs a complete FinOps analysis over parsed log records, model prices, and optional budget rules.</summary>
    /// <param name="records">Parsed usage log records.</param>
    /// <param name="prices">Dated model price table.</param>
    /// <param name="command">Command mode: report, savings, or budget.</param>
    /// <param name="groupBy">Grouping dimension: feature, model, or day.</param>
    /// <param name="budgets">Optional budget rules to evaluate SK032-R04.</param>
    /// <returns>A deterministic <see cref="AnalysisReport"/>.</returns>
    public static AnalysisReport Analyze(
        IReadOnlyList<LogRecord> records,
        PriceTable prices,
        string command = "report",
        string groupBy = "feature",
        IReadOnlyList<BudgetRule>? budgets = null)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(groupBy);

        var normalizedGroupBy = NormalizeGroupBy(groupBy);
        var normalizedCommand = command.Trim().ToLowerInvariant();
        var findings = new List<Finding>();

        var callCosts = new decimal[records.Count];
        var unpricedModels = new Dictionary<string, int>(StringComparer.Ordinal);

        for (var i = 0; i < records.Count; i++)
        {
            var rec = records[i];
            if (prices.Models.TryGetValue(rec.Model, out var price))
            {
                callCosts[i] = CalculateCallCost(rec, price);
            }
            else
            {
                callCosts[i] = 0m;
                if (!unpricedModels.ContainsKey(rec.Model))
                {
                    unpricedModels[rec.Model] = rec.LineNumber;
                }
            }
        }

        foreach (var kvp in unpricedModels.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            findings.Add(new Finding(
                "SK032-R06",
                "error",
                kvp.Key,
                $"Model '{kvp.Key}' has no price entry in prices.csv (effective {prices.EffectiveDate}).",
                0m,
                kvp.Value));
        }

        var totalInput = 0L;
        var totalCached = 0L;
        var totalCost = 0m;
        for (var i = 0; i < records.Count; i++)
        {
            totalInput += records[i].InputTokens;
            totalCached += records[i].CachedTokens;
            totalCost += callCosts[i];
        }

        totalCost = RoundUsd(totalCost);
        var overallCacheHitRate = totalInput > 0 ? RoundRatio((decimal)totalCached / totalInput) : 0m;

        var breakdown = BuildBreakdown(records, callCosts, normalizedGroupBy);
        var r01Savings = EvaluateR01CacheHitRate(records, prices, findings);
        var r02Savings = EvaluateR02BatchCandidates(records, callCosts, prices, findings);
        var r03Savings = EvaluateR03ModelFit(records, callCosts, prices, findings);
        var r05Savings = EvaluateR05DuplicateRetries(records, callCosts, findings);

        if (budgets is not null && budgets.Count > 0)
        {
            EvaluateR04Budgets(records, callCosts, totalCost, budgets, findings);
        }

        var totalSavings = RoundUsd(Math.Min(totalCost, r01Savings + r02Savings + r03Savings + r05Savings));
        var simulation = new ScenarioSimulation(
            BaselineCostUsd: totalCost,
            WithPromptCacheUsd: RoundUsd(Math.Max(0m, totalCost - r01Savings)),
            WithBatchApiUsd: RoundUsd(Math.Max(0m, totalCost - r02Savings)),
            WithModelFitUsd: RoundUsd(Math.Max(0m, totalCost - r03Savings)),
            EliminatingRetriesUsd: RoundUsd(Math.Max(0m, totalCost - r05Savings)),
            CombinedOptimizedUsd: RoundUsd(Math.Max(0m, totalCost - totalSavings)),
            TotalEstimatedSavingsUsd: totalSavings);

        var orderedFindings = findings
            .OrderBy(f => f.RuleId, StringComparer.Ordinal)
            .ThenBy(f => f.Subject, StringComparer.Ordinal)
            .ThenBy(f => f.LineNumber)
            .ToList();

        return new AnalysisReport(
            normalizedCommand,
            normalizedGroupBy,
            prices.EffectiveDate,
            records.Count,
            totalCost,
            overallCacheHitRate,
            breakdown,
            simulation,
            orderedFindings);
    }

    private static string NormalizeGroupBy(string groupBy)
    {
        var g = groupBy.Trim().ToLowerInvariant();
        return g switch
        {
            "feature" or "model" or "day" => g,
            _ => throw new LlmFinopsException("INVALID_GROUP_BY", $"Unsupported --group-by value '{groupBy}'. Expected feature, model, or day.")
        };
    }

    private static List<CostBreakdown> BuildBreakdown(IReadOnlyList<LogRecord> records, decimal[] callCosts, string groupBy)
    {
        var groups = new Dictionary<string, (int Calls, long Input, long Output, long Cached, decimal Cost)>(StringComparer.Ordinal);
        for (var i = 0; i < records.Count; i++)
        {
            var r = records[i];
            var key = groupBy switch
            {
                "model" => r.Model,
                "day" => r.Day,
                _ => r.Feature
            };

            if (!groups.TryGetValue(key, out var acc))
            {
                acc = (0, 0L, 0L, 0L, 0m);
            }

            groups[key] = (
                acc.Calls + 1,
                acc.Input + r.InputTokens,
                acc.Output + r.OutputTokens,
                acc.Cached + r.CachedTokens,
                acc.Cost + callCosts[i]);
        }

        var result = new List<CostBreakdown>(groups.Count);
        foreach (var kvp in groups.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            var v = kvp.Value;
            var hitRate = v.Input > 0 ? RoundRatio((decimal)v.Cached / v.Input) : 0m;
            result.Add(new CostBreakdown(
                groupBy,
                kvp.Key,
                v.Calls,
                v.Input,
                v.Output,
                v.Cached,
                RoundUsd(v.Cost),
                hitRate));
        }

        return result;
    }

    private static decimal EvaluateR01CacheHitRate(IReadOnlyList<LogRecord> records, PriceTable prices, List<Finding> findings)
    {
        var savingsTotal = 0m;
        var byFeature = records
            .Select((rec, idx) => (Record: rec, Index: idx))
            .GroupBy(x => x.Record.Feature, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal);

        foreach (var group in byFeature)
        {
            var items = group.ToList();
            if (items.Count < 2)
            {
                continue;
            }

            var totalInput = items.Sum(x => x.Record.InputTokens);
            var totalCached = items.Sum(x => x.Record.CachedTokens);
            if (totalInput <= 0)
            {
                continue;
            }

            var hitRate = (decimal)totalCached / totalInput;
            if (hitRate >= 0.30m)
            {
                continue;
            }

            var repeatedPrefixCount = items
                .Where(x => !string.IsNullOrWhiteSpace(x.Record.PromptPrefix))
                .GroupBy(x => x.Record.PromptPrefix, StringComparer.Ordinal)
                .Where(g => g.Count() >= 2)
                .Sum(g => g.Count());

            if (repeatedPrefixCount < 2)
            {
                continue;
            }

            var featureSavings = 0m;
            foreach (var item in items)
            {
                if (!prices.Models.TryGetValue(item.Record.Model, out var price))
                {
                    continue;
                }

                var targetCachedTokens = (long)(item.Record.InputTokens * 0.75m);
                var additionalCached = Math.Max(0L, targetCachedTokens - item.Record.CachedTokens);
                var unitDiff = Math.Max(0m, price.InputPerMillion - price.CachedInputPerMillion);
                featureSavings += (additionalCached * unitDiff) / OneMillion;
            }

            featureSavings = RoundUsd(featureSavings);
            savingsTotal += featureSavings;
            var firstLine = items.Min(x => x.Record.LineNumber);
            var pct = RoundRatio(hitRate * 100m).ToString("0.00", CultureInfo.InvariantCulture);
            findings.Add(new Finding(
                "SK032-R01",
                "warning",
                group.Key,
                $"Feature '{group.Key}' has cache hit rate {pct}% (< 30.00%) across {repeatedPrefixCount} calls with repeated prompt prefixes.",
                featureSavings,
                firstLine));
        }

        return RoundUsd(savingsTotal);
    }

    private static decimal EvaluateR02BatchCandidates(
        IReadOnlyList<LogRecord> records,
        decimal[] callCosts,
        PriceTable prices,
        List<Finding> findings)
    {
        var savingsTotal = 0m;
        var byFeature = records
            .Select((rec, idx) => (Record: rec, Cost: callCosts[idx]))
            .GroupBy(x => x.Record.Feature, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal);

        foreach (var group in byFeature)
        {
            var items = group.ToList();
            var nonInteractiveItems = items.Where(x => IsBatchCandidateCall(x.Record)).ToList();
            if (nonInteractiveItems.Count == 0)
            {
                continue;
            }

            var featureSavings = 0m;
            foreach (var item in nonInteractiveItems)
            {
                var discount = prices.Models.TryGetValue(item.Record.Model, out var p) ? p.BatchDiscountRatio : 0.50m;
                featureSavings += item.Cost * discount;
            }

            featureSavings = RoundUsd(featureSavings);
            savingsTotal += featureSavings;
            var firstLine = nonInteractiveItems.Min(x => x.Record.LineNumber);
            findings.Add(new Finding(
                "SK032-R02",
                "warning",
                group.Key,
                $"Feature '{group.Key}' has {nonInteractiveItems.Count} non-interactive/off-peak calls suitable for Batch API.",
                featureSavings,
                firstLine));
        }

        return RoundUsd(savingsTotal);
    }

    private static bool IsBatchCandidateCall(LogRecord record)
    {
        if (!record.IsInteractive)
        {
            return true;
        }

        var f = record.Feature.ToLowerInvariant();
        var isBatchNamed = f.Contains("nightly", StringComparison.Ordinal) ||
                           f.Contains("batch", StringComparison.Ordinal) ||
                           f.Contains("backfill", StringComparison.Ordinal) ||
                           f.Contains("digest", StringComparison.Ordinal) ||
                           f.Contains("offline", StringComparison.Ordinal);
        if (isBatchNamed)
        {
            return true;
        }

        return record.Hour is >= 0 and <= 5 && record.LatencyMs >= 1500;
    }

    private static decimal EvaluateR03ModelFit(
        IReadOnlyList<LogRecord> records,
        decimal[] callCosts,
        PriceTable prices,
        List<Finding> findings)
    {
        var savingsTotal = 0m;
        var byFeatureModel = records
            .Select((rec, idx) => (Record: rec, Cost: callCosts[idx]))
            .GroupBy(x => (x.Record.Feature, x.Record.Model))
            .OrderBy(g => g.Key.Feature, StringComparer.Ordinal)
            .ThenBy(g => g.Key.Model, StringComparer.Ordinal);

        foreach (var group in byFeatureModel)
        {
            if (!prices.Models.TryGetValue(group.Key.Model, out var price))
            {
                continue;
            }

            var isExpensiveTier = price.InputPerMillion >= 2.00m || price.OutputPerMillion >= 8.00m;
            if (!isExpensiveTier)
            {
                continue;
            }

            var items = group.ToList();
            var avgOutput = items.Average(x => (decimal)x.Record.OutputTokens);
            var maxOutput = items.Max(x => x.Record.OutputTokens);
            if (avgOutput > 60m || maxOutput > 100L)
            {
                continue;
            }

            var groupCost = items.Sum(x => x.Cost);
            var fitSavings = RoundUsd(groupCost * 0.70m);
            savingsTotal += fitSavings;
            var firstLine = items.Min(x => x.Record.LineNumber);
            var avgOutStr = RoundRatio(avgOutput).ToString("0.00", CultureInfo.InvariantCulture);
            findings.Add(new Finding(
                "SK032-R03",
                "warning",
                $"{group.Key.Feature}/{group.Key.Model}",
                $"Expensive model '{group.Key.Model}' used on feature '{group.Key.Feature}' with short responses (avg {avgOutStr} output tokens).",
                fitSavings,
                firstLine));
        }

        return RoundUsd(savingsTotal);
    }

    private static void EvaluateR04Budgets(
        IReadOnlyList<LogRecord> records,
        decimal[] callCosts,
        decimal totalCost,
        IReadOnlyList<BudgetRule> budgets,
        List<Finding> findings)
    {
        foreach (var budget in budgets)
        {
            var actualSpend = ComputeScopeSpend(records, callCosts, totalCost, budget.Scope, budget.Target);
            var projectedSpend = RoundUsd(actualSpend * budget.ProjectedMultiplier);
            var alertThresholdUsd = RoundUsd(budget.LimitUsd * budget.AlertThresholdRatio);

            if (actualSpend > budget.LimitUsd)
            {
                var overage = RoundUsd(actualSpend - budget.LimitUsd);
                findings.Add(new Finding(
                    "SK032-R04",
                    "error",
                    $"{budget.Scope}:{budget.Target}",
                    $"Budget exceeded for '{budget.Scope}:{budget.Target}': spend {FormatUsd(actualSpend)} USD > limit {FormatUsd(budget.LimitUsd)} USD.",
                    overage,
                    1));
            }
            else if (projectedSpend > budget.LimitUsd)
            {
                var projectedOverage = RoundUsd(projectedSpend - budget.LimitUsd);
                findings.Add(new Finding(
                    "SK032-R04",
                    "error",
                    $"{budget.Scope}:{budget.Target}",
                    $"Budget projected to be exceeded for '{budget.Scope}:{budget.Target}': projected {FormatUsd(projectedSpend)} USD > limit {FormatUsd(budget.LimitUsd)} USD (alert threshold {FormatUsd(alertThresholdUsd)} USD).",
                    projectedOverage,
                    1));
            }
            else if (actualSpend >= alertThresholdUsd && budget.LimitUsd > 0m)
            {
                findings.Add(new Finding(
                    "SK032-R04",
                    "warning",
                    $"{budget.Scope}:{budget.Target}",
                    $"Budget alert threshold reached for '{budget.Scope}:{budget.Target}': spend {FormatUsd(actualSpend)} USD >= alert threshold {FormatUsd(alertThresholdUsd)} USD.",
                    0m,
                    1));
            }
        }
    }

    private static decimal ComputeScopeSpend(
        IReadOnlyList<LogRecord> records,
        decimal[] callCosts,
        decimal totalCost,
        string scope,
        string target)
    {
        if (string.Equals(scope, "total", StringComparison.OrdinalIgnoreCase) || string.Equals(target, "*", StringComparison.Ordinal))
        {
            return totalCost;
        }

        var sum = 0m;
        for (var i = 0; i < records.Count; i++)
        {
            var match = scope switch
            {
                "feature" => string.Equals(records[i].Feature, target, StringComparison.Ordinal),
                "model" => string.Equals(records[i].Model, target, StringComparison.Ordinal),
                "day" => string.Equals(records[i].Day, target, StringComparison.Ordinal),
                _ => false
            };

            if (match)
            {
                sum += callCosts[i];
            }
        }

        return RoundUsd(sum);
    }

    private static decimal EvaluateR05DuplicateRetries(
        IReadOnlyList<LogRecord> records,
        decimal[] callCosts,
        List<Finding> findings)
    {
        var savingsTotal = 0m;
        var seenRequests = new HashSet<string>(StringComparer.Ordinal);
        var retryByFeature = new Dictionary<string, (int Count, decimal Cost, int FirstLine)>(StringComparer.Ordinal);

        for (var i = 0; i < records.Count; i++)
        {
            var rec = records[i];
            var isDuplicateRequest = !string.IsNullOrWhiteSpace(rec.RequestId) && !seenRequests.Add(rec.RequestId);
            var isRetry = rec.Attempt > 1 || isDuplicateRequest;
            if (!isRetry)
            {
                continue;
            }

            if (!retryByFeature.TryGetValue(rec.Feature, out var acc))
            {
                acc = (0, 0m, rec.LineNumber);
            }

            retryByFeature[rec.Feature] = (acc.Count + 1, acc.Cost + callCosts[i], Math.Min(acc.FirstLine, rec.LineNumber));
        }

        foreach (var kvp in retryByFeature.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            var dupCost = RoundUsd(kvp.Value.Cost);
            savingsTotal += dupCost;
            findings.Add(new Finding(
                "SK032-R05",
                "warning",
                kvp.Key,
                $"Feature '{kvp.Key}' has {kvp.Value.Count} retry calls paying for duplicate tokens ({FormatUsd(dupCost)} USD).",
                dupCost,
                kvp.Value.FirstLine));
        }

        return RoundUsd(savingsTotal);
    }

    internal static decimal RoundUsd(decimal value)
    {
        return decimal.Round(value, 6, MidpointRounding.ToEven);
    }

    internal static decimal RoundRatio(decimal value)
    {
        return decimal.Round(value, 4, MidpointRounding.ToEven);
    }

    internal static string FormatUsd(decimal value)
    {
        return RoundUsd(value).ToString("0.000000", CultureInfo.InvariantCulture);
    }
}
