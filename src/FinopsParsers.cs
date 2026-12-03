using System.Globalization;
using System.Text.Json;

namespace Trysac.LlmFinops;

/// <summary>Deterministic parsers for LLM usage logs (CSV and JSONL), price tables, field mappings, and budgets.</summary>
public static class FinopsParsers
{
    /// <summary>Maximum allowed input characters (10 MB) for any parsed text payload.</summary>
    public const int MaxInputCharacters = 10_000_000;

    /// <summary>Maximum allowed rows in an in-memory log or configuration file.</summary>
    public const int MaxRows = 100_000;

    /// <summary>Parses a YAML key-value field mapping configuration.</summary>
    /// <param name="yamlText">Raw YAML mapping text.</param>
    /// <returns>A configured <see cref="FieldMapping"/>.</returns>
    public static FieldMapping ParseMappingYaml(string yamlText)
    {
        ValidateInputSize(yamlText, nameof(yamlText));
        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var lines = SplitLines(yamlText);
        for (var i = 0; i < lines.Length; i++)
        {
            var line = StripComment(lines[i]).Trim();
            if (line.Length == 0 || string.Equals(line, "fields:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var colonIndex = line.IndexOf(':', StringComparison.Ordinal);
            if (colonIndex <= 0)
            {
                throw new LlmFinopsException("INVALID_MAPPING", $"Invalid mapping entry at line {i + 1}.");
            }

            var key = line[..colonIndex].Trim().Trim('"', '\'');
            var val = line[(colonIndex + 1)..].Trim().Trim('"', '\'');
            if (key.Length == 0 || val.Length == 0)
            {
                throw new LlmFinopsException("INVALID_MAPPING", $"Empty mapping key or value at line {i + 1}.");
            }

            aliases[key] = val;
        }

        return new FieldMapping(aliases);
    }

    /// <summary>Parses a dated CSV price table.</summary>
    /// <param name="csvText">Raw CSV text containing model prices.</param>
    /// <returns>The parsed <see cref="PriceTable"/>.</returns>
    public static PriceTable ParsePricesCsv(string csvText)
    {
        ValidateInputSize(csvText, nameof(csvText));
        var lines = SplitLines(csvText);
        var nonEmptyLines = new List<(string Line, int LineNumber)>();
        for (var i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.Length > 0 && !trimmed.StartsWith('#'))
            {
                nonEmptyLines.Add((trimmed, i + 1));
            }
        }

        if (nonEmptyLines.Count < 2)
        {
            throw new LlmFinopsException("INVALID_PRICES", "Price table CSV must contain a header and at least one model row.");
        }

        var headers = SplitCsvLine(nonEmptyLines[0].Line);
        var colIndex = BuildHeaderMap(headers);
        RequireColumn(colIndex, "model", "INVALID_PRICES");
        RequireColumn(colIndex, "input_per_million", "INVALID_PRICES");
        RequireColumn(colIndex, "output_per_million", "INVALID_PRICES");

        var models = new Dictionary<string, ModelPrice>(StringComparer.Ordinal);
        var latestDate = "1970-01-01";

        for (var i = 1; i < nonEmptyLines.Count; i++)
        {
            var (line, lineNum) = nonEmptyLines[i];
            var cols = SplitCsvLine(line);
            var model = GetColumn(cols, colIndex, "model").Trim();
            if (model.Length == 0)
            {
                throw new LlmFinopsException("INVALID_PRICES", $"Missing model name at line {lineNum}.");
            }

            var inputPrice = ParseNonNegativeDecimal(GetColumn(cols, colIndex, "input_per_million"), "input_per_million", lineNum, "INVALID_PRICES");
            var outputPrice = ParseNonNegativeDecimal(GetColumn(cols, colIndex, "output_per_million"), "output_per_million", lineNum, "INVALID_PRICES");
            var cachedStr = GetOptionalColumn(cols, colIndex, "cached_input_per_million");
            var cachedPrice = string.IsNullOrWhiteSpace(cachedStr)
                ? decimal.Round(inputPrice * 0.25m, 6, MidpointRounding.ToEven)
                : ParseNonNegativeDecimal(cachedStr, "cached_input_per_million", lineNum, "INVALID_PRICES");

            var batchStr = GetOptionalColumn(cols, colIndex, "batch_discount_ratio");
            var batchDiscount = string.IsNullOrWhiteSpace(batchStr)
                ? 0.50m
                : ParseNonNegativeDecimal(batchStr, "batch_discount_ratio", lineNum, "INVALID_PRICES");
            if (batchDiscount > 1.0m)
            {
                throw new LlmFinopsException("INVALID_PRICES", $"batch_discount_ratio must be <= 1.0 at line {lineNum}.");
            }

            var effectiveDate = GetOptionalColumn(cols, colIndex, "effective_date");
            if (string.IsNullOrWhiteSpace(effectiveDate))
            {
                effectiveDate = "2026-01-01";
            }

            if (string.CompareOrdinal(effectiveDate, latestDate) > 0)
            {
                latestDate = effectiveDate;
            }

            models[model] = new ModelPrice(model, inputPrice, outputPrice, cachedPrice, batchDiscount, effectiveDate);
        }

        return new PriceTable(latestDate, models);
    }

    /// <summary>Parses a YAML or CSV budgets specification.</summary>
    /// <param name="budgetsText">Raw budgets YAML or CSV content.</param>
    /// <returns>Ordered list of <see cref="BudgetRule"/> items.</returns>
    public static IReadOnlyList<BudgetRule> ParseBudgetsYaml(string budgetsText)
    {
        ValidateInputSize(budgetsText, nameof(budgetsText));
        var lines = SplitLines(budgetsText);
        var rules = new List<BudgetRule>();

        string? scope = null;
        string? target = null;
        decimal? limitUsd = null;
        var alertRatio = 0.80m;
        var projectedMultiplier = 1.00m;

        void FlushCurrent(int lineNum)
        {
            if (scope is null && target is null && limitUsd is null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(scope) || string.IsNullOrWhiteSpace(target) || limitUsd is null)
            {
                throw new LlmFinopsException("INVALID_BUDGETS", $"Incomplete budget entry near line {lineNum}.");
            }

            rules.Add(new BudgetRule(scope, target, limitUsd.Value, alertRatio, projectedMultiplier));
            scope = null;
            target = null;
            limitUsd = null;
            alertRatio = 0.80m;
            projectedMultiplier = 1.00m;
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var raw = StripComment(lines[i]).Trim();
            if (raw.Length == 0 || string.Equals(raw, "budgets:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (raw.StartsWith('-'))
            {
                FlushCurrent(i + 1);
                raw = raw[1..].Trim();
                if (raw.Length == 0)
                {
                    continue;
                }
            }

            var colonIndex = raw.IndexOf(':', StringComparison.Ordinal);
            if (colonIndex <= 0)
            {
                throw new LlmFinopsException("INVALID_BUDGETS", $"Invalid budget line at line {i + 1}.");
            }

            var key = raw[..colonIndex].Trim().Trim('"', '\'').ToLowerInvariant();
            var val = raw[(colonIndex + 1)..].Trim().Trim('"', '\'');
            switch (key)
            {
                case "scope":
                    scope = val.ToLowerInvariant();
                    break;
                case "target":
                    target = val;
                    break;
                case "limit_usd":
                    limitUsd = ParseNonNegativeDecimal(val, "limit_usd", i + 1, "INVALID_BUDGETS");
                    break;
                case "alert_threshold_ratio":
                    alertRatio = ParseNonNegativeDecimal(val, "alert_threshold_ratio", i + 1, "INVALID_BUDGETS");
                    break;
                case "projected_multiplier":
                    projectedMultiplier = ParseNonNegativeDecimal(val, "projected_multiplier", i + 1, "INVALID_BUDGETS");
                    break;
                default:
                    throw new LlmFinopsException("INVALID_BUDGETS", $"Unknown budget property '{key}' at line {i + 1}.");
            }
        }

        FlushCurrent(lines.Length);
        if (rules.Count == 0)
        {
            throw new LlmFinopsException("INVALID_BUDGETS", "At least one budget rule must be defined.");
        }

        return rules;
    }

    /// <summary>Parses exported LLM usage logs from CSV or JSONL text.</summary>
    /// <param name="logText">Raw log file content (CSV or JSONL).</param>
    /// <param name="mapping">Optional field mapping for custom column names.</param>
    /// <returns>List of parsed <see cref="LogRecord"/> items.</returns>
    public static IReadOnlyList<LogRecord> ParseLogs(string logText, FieldMapping? mapping = null)
    {
        ValidateInputSize(logText, nameof(logText));
        var activeMapping = mapping ?? new FieldMapping();
        var trimmed = logText.Trim();
        if (trimmed.Length == 0)
        {
            return Array.Empty<LogRecord>();
        }

        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
        {
            return ParseJsonLogs(logText, activeMapping);
        }

        return ParseCsvLogs(logText, activeMapping);
    }

    private static List<LogRecord> ParseCsvLogs(string csvText, FieldMapping mapping)
    {
        var lines = SplitLines(csvText);
        if (lines.Length > MaxRows)
        {
            throw new LlmFinopsException("INPUT_TOO_LARGE", "Log file exceeds maximum allowed row count.");
        }

        var headerLineIndex = -1;
        for (var i = 0; i < lines.Length; i++)
        {
            var t = lines[i].Trim();
            if (t.Length > 0 && !t.StartsWith('#'))
            {
                headerLineIndex = i;
                break;
            }
        }

        if (headerLineIndex < 0)
        {
            return new List<LogRecord>();
        }

        var headers = SplitCsvLine(lines[headerLineIndex].Trim());
        var colIndex = BuildHeaderMap(headers);

        var tsCol = mapping.Resolve("timestamp");
        var modelCol = mapping.Resolve("model");
        var featureCol = mapping.Resolve("feature");
        var inputCol = mapping.Resolve("input_tokens");
        var outputCol = mapping.Resolve("output_tokens");
        var cachedCol = mapping.Resolve("cached_tokens");
        var latencyCol = mapping.Resolve("latency_ms");
        var prefixCol = mapping.Resolve("prompt_prefix");
        var interactiveCol = mapping.Resolve("interactive");
        var attemptCol = mapping.Resolve("attempt");
        var requestIdCol = mapping.Resolve("request_id");

        RequireColumn(colIndex, tsCol, "INVALID_LOGS");
        RequireColumn(colIndex, modelCol, "INVALID_LOGS");
        RequireColumn(colIndex, featureCol, "INVALID_LOGS");
        RequireColumn(colIndex, inputCol, "INVALID_LOGS");
        RequireColumn(colIndex, outputCol, "INVALID_LOGS");

        var records = new List<LogRecord>();
        for (var i = headerLineIndex + 1; i < lines.Length; i++)
        {
            var raw = lines[i].Trim();
            if (raw.Length == 0 || raw.StartsWith('#'))
            {
                continue;
            }

            var lineNum = i + 1;
            var cols = SplitCsvLine(raw);
            var timestamp = GetColumn(cols, colIndex, tsCol).Trim();
            var (day, hour) = ParseDayAndHour(timestamp, lineNum);
            var model = GetColumn(cols, colIndex, modelCol).Trim();
            var feature = GetColumn(cols, colIndex, featureCol).Trim();
            if (model.Length == 0 || feature.Length == 0)
            {
                throw new LlmFinopsException("INVALID_LOGS", $"Model and feature must be non-empty at line {lineNum}.");
            }

            var inputTokens = ParseNonNegativeLong(GetColumn(cols, colIndex, inputCol), "input_tokens", lineNum);
            var outputTokens = ParseNonNegativeLong(GetColumn(cols, colIndex, outputCol), "output_tokens", lineNum);
            var cachedStr = GetOptionalColumn(cols, colIndex, cachedCol);
            var cachedTokens = string.IsNullOrWhiteSpace(cachedStr) ? 0L : ParseNonNegativeLong(cachedStr, "cached_tokens", lineNum);
            if (cachedTokens > inputTokens)
            {
                throw new LlmFinopsException("INVALID_LOGS", $"cached_tokens cannot exceed input_tokens at line {lineNum}.");
            }

            var latencyStr = GetOptionalColumn(cols, colIndex, latencyCol);
            var latencyMs = string.IsNullOrWhiteSpace(latencyStr) ? 0L : ParseNonNegativeLong(latencyStr, "latency_ms", lineNum);
            var prefix = GetOptionalColumn(cols, colIndex, prefixCol);
            var interactiveStr = GetOptionalColumn(cols, colIndex, interactiveCol);
            var isInteractive = ParseInteractive(interactiveStr, lineNum);
            var attemptStr = GetOptionalColumn(cols, colIndex, attemptCol);
            var attempt = string.IsNullOrWhiteSpace(attemptStr) ? 1 : (int)ParseNonNegativeLong(attemptStr, "attempt", lineNum);
            if (attempt < 1)
            {
                throw new LlmFinopsException("INVALID_LOGS", $"attempt must be >= 1 at line {lineNum}.");
            }

            var requestId = GetOptionalColumn(cols, colIndex, requestIdCol);
            records.Add(new LogRecord(
                timestamp,
                day,
                hour,
                model,
                feature,
                inputTokens,
                outputTokens,
                cachedTokens,
                latencyMs,
                prefix,
                isInteractive,
                attempt,
                requestId,
                lineNum));
        }

        return records;
    }

    private static List<LogRecord> ParseJsonLogs(string jsonText, FieldMapping mapping)
    {
        var records = new List<LogRecord>();
        var lines = SplitLines(jsonText);
        if (lines.Length > MaxRows)
        {
            throw new LlmFinopsException("INPUT_TOO_LARGE", "JSONL log file exceeds maximum allowed row count.");
        }

        var tsProp = mapping.Resolve("timestamp");
        var modelProp = mapping.Resolve("model");
        var featureProp = mapping.Resolve("feature");
        var inputProp = mapping.Resolve("input_tokens");
        var outputProp = mapping.Resolve("output_tokens");
        var cachedProp = mapping.Resolve("cached_tokens");
        var latencyProp = mapping.Resolve("latency_ms");
        var prefixProp = mapping.Resolve("prompt_prefix");
        var interactiveProp = mapping.Resolve("interactive");
        var attemptProp = mapping.Resolve("attempt");
        var requestIdProp = mapping.Resolve("request_id");

        for (var i = 0; i < lines.Length; i++)
        {
            var raw = lines[i].Trim();
            if (raw.Length == 0)
            {
                continue;
            }

            var lineNum = i + 1;
            try
            {
                using var doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 16 });
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    throw new LlmFinopsException("INVALID_LOGS", $"Expected JSON object at line {lineNum}.");
                }

                var root = doc.RootElement;
                var timestamp = GetJsonString(root, tsProp, lineNum, required: true);
                var (day, hour) = ParseDayAndHour(timestamp, lineNum);
                var model = GetJsonString(root, modelProp, lineNum, required: true);
                var feature = GetJsonString(root, featureProp, lineNum, required: true);
                var inputTokens = GetJsonLong(root, inputProp, lineNum, required: true, defaultValue: 0L);
                var outputTokens = GetJsonLong(root, outputProp, lineNum, required: true, defaultValue: 0L);
                var cachedTokens = GetJsonLong(root, cachedProp, lineNum, required: false, defaultValue: 0L);
                if (cachedTokens > inputTokens)
                {
                    throw new LlmFinopsException("INVALID_LOGS", $"cached_tokens cannot exceed input_tokens at line {lineNum}.");
                }

                var latencyMs = GetJsonLong(root, latencyProp, lineNum, required: false, defaultValue: 0L);
                var prefix = GetJsonString(root, prefixProp, lineNum, required: false);
                var isInteractive = GetJsonBool(root, interactiveProp, lineNum, defaultValue: true);
                var attempt = (int)GetJsonLong(root, attemptProp, lineNum, required: false, defaultValue: 1L);
                if (attempt < 1)
                {
                    throw new LlmFinopsException("INVALID_LOGS", $"attempt must be >= 1 at line {lineNum}.");
                }

                var requestId = GetJsonString(root, requestIdProp, lineNum, required: false);
                records.Add(new LogRecord(
                    timestamp,
                    day,
                    hour,
                    model,
                    feature,
                    inputTokens,
                    outputTokens,
                    cachedTokens,
                    latencyMs,
                    prefix,
                    isInteractive,
                    attempt,
                    requestId,
                    lineNum));
            }
            catch (JsonException ex)
            {
                throw new LlmFinopsException("INVALID_LOGS", $"Malformed JSON log entry at line {lineNum}.", ex);
            }
        }

        return records;
    }

    private static string GetJsonString(JsonElement obj, string propName, int lineNum, bool required)
    {
        if (obj.TryGetProperty(propName, out var el) && el.ValueKind == JsonValueKind.String)
        {
            var val = el.GetString()?.Trim() ?? string.Empty;
            if (required && val.Length == 0)
            {
                throw new LlmFinopsException("INVALID_LOGS", $"Property '{propName}' cannot be empty at line {lineNum}.");
            }

            return val;
        }

        if (required)
        {
            throw new LlmFinopsException("INVALID_LOGS", $"Missing required property '{propName}' at line {lineNum}.");
        }

        return string.Empty;
    }

    private static long GetJsonLong(JsonElement obj, string propName, int lineNum, bool required, long defaultValue)
    {
        if (obj.TryGetProperty(propName, out var el))
        {
            if (el.ValueKind == JsonValueKind.Number && el.TryGetInt64(out var val) && val >= 0)
            {
                return val;
            }

            throw new LlmFinopsException("INVALID_LOGS", $"Property '{propName}' must be a non-negative integer at line {lineNum}.");
        }

        if (required)
        {
            throw new LlmFinopsException("INVALID_LOGS", $"Missing required numeric property '{propName}' at line {lineNum}.");
        }

        return defaultValue;
    }

    private static bool GetJsonBool(JsonElement obj, string propName, int lineNum, bool defaultValue)
    {
        if (!obj.TryGetProperty(propName, out var el))
        {
            return defaultValue;
        }

        return el.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => ParseInteractive(el.GetString() ?? string.Empty, lineNum),
            _ => throw new LlmFinopsException("INVALID_LOGS", $"Property '{propName}' must be a boolean at line {lineNum}.")
        };
    }

    private static void ValidateInputSize(string input, string paramName)
    {
        ArgumentNullException.ThrowIfNull(input, paramName);
        if (input.Length > MaxInputCharacters)
        {
            throw new LlmFinopsException("INPUT_TOO_LARGE", $"Input '{paramName}' exceeds maximum allowed length of {MaxInputCharacters} characters.");
        }
    }

    private static string[] SplitLines(string text)
    {
        return text.Replace("\r\n", "\n", StringComparison.Ordinal)
                   .Replace('\r', '\n')
                   .Split('\n');
    }

    private static string StripComment(string line)
    {
        var idx = line.IndexOf('#', StringComparison.Ordinal);
        return idx >= 0 ? line[..idx] : line;
    }

    private static string[] SplitCsvLine(string line)
    {
        var parts = line.Split(',');
        for (var i = 0; i < parts.Length; i++)
        {
            parts[i] = parts[i].Trim().Trim('"');
        }

        return parts;
    }

    private static Dictionary<string, int> BuildHeaderMap(string[] headers)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < headers.Length; i++)
        {
            if (headers[i].Length > 0)
            {
                map[headers[i]] = i;
            }
        }

        return map;
    }

    private static void RequireColumn(Dictionary<string, int> map, string column, string code)
    {
        if (!map.ContainsKey(column))
        {
            throw new LlmFinopsException(code, $"Missing required column '{column}'.");
        }
    }

    private static string GetColumn(string[] cols, Dictionary<string, int> map, string column)
    {
        if (map.TryGetValue(column, out var idx) && idx < cols.Length)
        {
            return cols[idx];
        }

        return string.Empty;
    }

    private static string GetOptionalColumn(string[] cols, Dictionary<string, int> map, string column)
    {
        return GetColumn(cols, map, column).Trim();
    }

    private static decimal ParseNonNegativeDecimal(string text, string fieldName, int lineNum, string errorCode)
    {
        if (!decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var val) || val < 0m)
        {
            throw new LlmFinopsException(errorCode, $"Invalid non-negative decimal for '{fieldName}' at line {lineNum}.");
        }

        return val;
    }

    private static long ParseNonNegativeLong(string text, string fieldName, int lineNum)
    {
        if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var val) || val < 0L)
        {
            throw new LlmFinopsException("INVALID_LOGS", $"Invalid non-negative integer for '{fieldName}' at line {lineNum}.");
        }

        return val;
    }

    private static (string Day, int Hour) ParseDayAndHour(string timestamp, int lineNum)
    {
        if (timestamp.Length >= 10 &&
            DateTimeOffset.TryParse(timestamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dto))
        {
            return (dto.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), dto.Hour);
        }

        throw new LlmFinopsException("INVALID_LOGS", $"Invalid ISO-8601 timestamp at line {lineNum}.");
    }

    private static bool ParseInteractive(string value, int lineNum)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        if (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "1", StringComparison.Ordinal) || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "0", StringComparison.Ordinal) || string.Equals(value, "no", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        throw new LlmFinopsException("INVALID_LOGS", $"Invalid boolean value for 'interactive' at line {lineNum}.");
    }
}
