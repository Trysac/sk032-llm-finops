namespace Trysac.LlmFinops;

/// <summary>Deterministic command-line interface runner for the <c>llm-finops</c> tool.</summary>
public static class CliRunner
{
    /// <summary>Executes the CLI with the specified arguments and output streams.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <param name="stdout">Standard output writer.</param>
    /// <param name="stderr">Standard error writer.</param>
    /// <returns>Exit code: 0 when no findings, 1 when findings are reported, 2 on usage or unpriced-model error.</returns>
    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);

        if (args.Length == 0 || args.Contains("--help", StringComparer.Ordinal) || args.Contains("-h", StringComparer.Ordinal))
        {
            WriteUsage(stdout);
            return args.Length == 0 ? 2 : 0;
        }

        var command = "report";
        var startIdx = 0;
        if (!args[0].StartsWith('-'))
        {
            command = args[0].Trim().ToLowerInvariant();
            startIdx = 1;
        }

        if (command is not ("report" or "savings" or "budget"))
        {
            stderr.Write($"Unknown command '{command}'. Expected 'report', 'savings', or 'budget'.\n");
            return 2;
        }

        string? inPath = null;
        string? pricesPath = null;
        string? budgetsPath = null;
        string? mappingPath = null;
        var groupBy = "feature";
        var format = "md";
        var allowUnpriced = false;

        for (var i = startIdx; i < args.Length; i++)
        {
            var flag = args[i];
            if (string.Equals(flag, "--allow-unpriced", StringComparison.Ordinal))
            {
                allowUnpriced = true;
                continue;
            }

            if (i + 1 >= args.Length)
            {
                stderr.Write($"Missing value for option '{flag}'.\n");
                return 2;
            }

            var val = args[++i];
            switch (flag)
            {
                case "--in":
                    inPath = val;
                    break;
                case "--prices":
                    pricesPath = val;
                    break;
                case "--budgets":
                    budgetsPath = val;
                    break;
                case "--mapping":
                    mappingPath = val;
                    break;
                case "--group-by":
                    groupBy = val;
                    break;
                case "--format":
                    format = val;
                    break;
                default:
                    stderr.Write($"Unknown option '{flag}'.\n");
                    return 2;
            }
        }

        if (string.IsNullOrWhiteSpace(inPath) || string.IsNullOrWhiteSpace(pricesPath))
        {
            stderr.Write("Both --in and --prices are required.\n");
            return 2;
        }

        if (string.Equals(command, "budget", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(budgetsPath))
        {
            stderr.Write("The 'budget' command requires --budgets <file>.\n");
            return 2;
        }

        try
        {
            var logText = ReadFileContent(inPath);
            var pricesText = ReadFileContent(pricesPath);
            var mapping = string.IsNullOrWhiteSpace(mappingPath)
                ? null
                : FinopsParsers.ParseMappingYaml(ReadFileContent(mappingPath));
            IReadOnlyList<BudgetRule>? budgets = string.IsNullOrWhiteSpace(budgetsPath)
                ? null
                : FinopsParsers.ParseBudgetsYaml(ReadFileContent(budgetsPath));

            var priceTable = FinopsParsers.ParsePricesCsv(pricesText);
            var records = FinopsParsers.ParseLogs(logText, mapping);
            var report = FinopsAnalyzer.Analyze(records, priceTable, command, groupBy, budgets);
            var rendered = ReportFormatter.Format(report, format);
            stdout.Write(rendered);

            var hasUnpricedModel = report.Findings.Any(f => string.Equals(f.RuleId, "SK032-R06", StringComparison.Ordinal));
            if (hasUnpricedModel && !allowUnpriced)
            {
                return 2;
            }

            return report.Findings.Count > 0 ? 1 : 0;
        }
        catch (LlmFinopsException ex)
        {
            stderr.Write($"{ex.Code}: {ex.Message}\n");
            return 2;
        }
        catch (IOException ex)
        {
            stderr.Write($"IO_ERROR: {ex.Message}\n");
            return 2;
        }
        catch (UnauthorizedAccessException ex)
        {
            stderr.Write($"IO_ERROR: {ex.Message}\n");
            return 2;
        }
    }

    private static string ReadFileContent(string path)
    {
        if (!File.Exists(path))
        {
            throw new LlmFinopsException("FILE_NOT_FOUND", $"Input file '{Path.GetFileName(path)}' does not exist.");
        }

        return File.ReadAllText(path);
    }

    private static void WriteUsage(TextWriter writer)
    {
        writer.Write(
            "llm-finops - Analyze LLM usage and cost from exported logs\n" +
            "Usage:\n" +
            "  llm-finops report --in <logs> --prices <prices.csv> [--group-by feature|model|day] [--format json|md]\n" +
            "  llm-finops savings --in <logs> --prices <prices.csv> [--format json|md]\n" +
            "  llm-finops budget --in <logs> --prices <prices.csv> --budgets <budgets.yaml> [--format json|md]\n");
    }
}
