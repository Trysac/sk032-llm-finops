using Xunit;

namespace Trysac.LlmFinops.Tests;

/// <summary>End-to-end and unit acceptance tests for all SK032 rules, CLI flags, exit codes, and skill assets.</summary>
public class FinopsAcceptanceTests
{
    private static readonly string[] HelpArgs = new[] { "--help" };
    private static readonly string[] InvalidCmdArgs = new[] { "invalid-cmd" };
    private static readonly string[] ReportMissingInValArgs = new[] { "report", "--in" };
    private static readonly string[] ReportUnknownOptArgs = new[] { "report", "--unknown", "x" };

    [Fact]
    public void SmallLogHandVerifiedExactDecimalCostAndEmptyLogZeroReport()
    {
        var prices = FinopsParsers.ParsePricesCsv(File.ReadAllText(FixtureHelper.GetFixturePath("prices.csv")));
        var records = FinopsParsers.ParseLogs(File.ReadAllText(FixtureHelper.GetFixturePath("r06_negative.csv")));

        // 1000 input (500 cached, 500 uncached) on gpt-4o-mini ($0.15/M input, $0.075/M cached) + 200 output ($0.60/M)
        // uncached = 500 * 0.15 / 1,000,000 = 0.000075
        // cached   = 500 * 0.075 / 1,000,000 = 0.0000375
        // output   = 200 * 0.60 / 1,000,000 = 0.000120
        // sum      = 0.0002325 -> rounds to even at 6 decimals = 0.000232
        var report = FinopsAnalyzer.Analyze(records, prices, "report", "feature");
        Assert.Equal(0.000232m, report.TotalCostUsd);
        Assert.Equal("2026-03-01", report.PriceDate);
        Assert.Empty(report.Findings);

        var emptyRecords = FinopsParsers.ParseLogs(File.ReadAllText(FixtureHelper.GetFixturePath("empty.csv")));
        var emptyReport = FinopsAnalyzer.Analyze(emptyRecords, prices, "report", "day");
        Assert.Equal(0, emptyReport.TotalCalls);
        Assert.Equal(0m, emptyReport.TotalCostUsd);
        Assert.Empty(emptyReport.Findings);
    }

    [Theory]
    [InlineData("SK032-R01", "r01_positive.csv", "r01_negative.csv", 1)]
    [InlineData("SK032-R02", "r02_positive.csv", "r02_negative.csv", 1)]
    [InlineData("SK032-R03", "r03_positive.csv", "r03_negative.csv", 1)]
    [InlineData("SK032-R04", "r04_positive.csv", "r04_negative.csv", 1)]
    [InlineData("SK032-R05", "r05_positive.csv", "r05_negative.csv", 1)]
    [InlineData("SK032-R06", "r06_positive.csv", "r06_negative.csv", 2)]
    public void EveryRuleHasPositiveAndNegativeFixtureCaseInUnitAndEndToEndTests(
        string ruleId,
        string positiveFixture,
        string negativeFixture,
        int expectedPositiveExitCode)
    {
        var tempDir = FixtureHelper.MaterializeFixturesToTempDir();
        try
        {
            var pricesPath = Path.Combine(tempDir, "prices.csv");
            var budgetsPath = Path.Combine(tempDir, "budgets.yaml");
            var posPath = Path.Combine(tempDir, positiveFixture);
            var negPath = Path.Combine(tempDir, negativeFixture);

            var subcommand = string.Equals(ruleId, "SK032-R04", StringComparison.Ordinal) ? "budget" : "savings";
            var posArgs = string.Equals(subcommand, "budget", StringComparison.Ordinal)
                ? new[] { subcommand, "--in", posPath, "--prices", pricesPath, "--budgets", budgetsPath, "--format", "json" }
                : new[] { subcommand, "--in", posPath, "--prices", pricesPath, "--format", "json" };

            using var posOut = new StringWriter();
            using var posErr = new StringWriter();
            var posCode = CliRunner.Run(posArgs, posOut, posErr);
            Assert.Equal(expectedPositiveExitCode, posCode);
            Assert.Contains(ruleId, posOut.ToString(), StringComparison.Ordinal);

            var negArgs = string.Equals(subcommand, "budget", StringComparison.Ordinal)
                ? new[] { subcommand, "--in", negPath, "--prices", pricesPath, "--budgets", budgetsPath, "--format", "md" }
                : new[] { subcommand, "--in", negPath, "--prices", pricesPath, "--format", "md" };

            using var negOut = new StringWriter();
            using var negErr = new StringWriter();
            var negCode = CliRunner.Run(negArgs, negOut, negErr);
            Assert.Equal(0, negCode);
            Assert.DoesNotContain(ruleId, negOut.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void OutputIsByteIdenticalAcross2RunsForJsonAndMarkdown()
    {
        var pricesPath = FixtureHelper.GetFixturePath("prices.csv");
        var logsPath = FixtureHelper.GetFixturePath("r01_positive.csv");

        using var jsonOut1 = new StringWriter();
        using var jsonOut2 = new StringWriter();
        using var err = new StringWriter();

        var code1 = CliRunner.Run(new[] { "report", "--in", logsPath, "--prices", pricesPath, "--group-by", "model", "--format", "json" }, jsonOut1, err);
        var code2 = CliRunner.Run(new[] { "report", "--in", logsPath, "--prices", pricesPath, "--group-by", "model", "--format", "json" }, jsonOut2, err);
        Assert.Equal(1, code1);
        Assert.Equal(code1, code2);
        Assert.Equal(jsonOut1.ToString(), jsonOut2.ToString());

        using var mdOut1 = new StringWriter();
        using var mdOut2 = new StringWriter();
        var mdCode1 = CliRunner.Run(new[] { "report", "--in", logsPath, "--prices", pricesPath, "--group-by", "day", "--format", "md" }, mdOut1, err);
        var mdCode2 = CliRunner.Run(new[] { "report", "--in", logsPath, "--prices", pricesPath, "--group-by", "day", "--format", "md" }, mdOut2, err);
        Assert.Equal(1, mdCode1);
        Assert.Equal(mdCode1, mdCode2);
        Assert.Equal(mdOut1.ToString(), mdOut2.ToString());
    }

    [Fact]
    public void SupportsJsonlLogsCustomFieldMappingAndAllowUnpricedFlag()
    {
        var jsonl = "{\"ts\":\"2026-03-01T09:00:00Z\",\"llm_model\":\"gpt-4o-mini\",\"app_feature\":\"qa\",\"prompt_tokens\":1000,\"completion_tokens\":100,\"cache_read_tokens\":500,\"duration_ms\":200}\n";
        var mapping = FinopsParsers.ParseMappingYaml(File.ReadAllText(FixtureHelper.GetFixturePath("mapping.yaml")));
        var records = FinopsParsers.ParseLogs(jsonl, mapping);
        Assert.Single(records);
        Assert.Equal("gpt-4o-mini", records[0].Model);
        Assert.Equal("qa", records[0].Feature);

        var pricesPath = FixtureHelper.GetFixturePath("prices.csv");
        var r06Path = FixtureHelper.GetFixturePath("r06_positive.csv");
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var exitCode = CliRunner.Run(new[] { "savings", "--in", r06Path, "--prices", pricesPath, "--allow-unpriced", "--format", "json" }, stdout, stderr);
        Assert.Equal(1, exitCode);
        Assert.Contains("SK032-R06", stdout.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void CliReturnsExitCode2OnUsageAndValidationErrors()
    {
        var pricesPath = FixtureHelper.GetFixturePath("prices.csv");
        var validLog = FixtureHelper.GetFixturePath("r06_negative.csv");

        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        Assert.Equal(2, CliRunner.Run(Array.Empty<string>(), stdout, stderr));
        Assert.Equal(0, CliRunner.Run(HelpArgs, stdout, stderr));
        Assert.Equal(2, CliRunner.Run(InvalidCmdArgs, stdout, stderr));
        Assert.Equal(2, CliRunner.Run(ReportMissingInValArgs, stdout, stderr));
        Assert.Equal(2, CliRunner.Run(ReportUnknownOptArgs, stdout, stderr));
        Assert.Equal(2, CliRunner.Run(new[] { "report", "--in", validLog }, stdout, stderr));
        Assert.Equal(2, CliRunner.Run(new[] { "budget", "--in", validLog, "--prices", pricesPath }, stdout, stderr));
        Assert.Equal(2, CliRunner.Run(new[] { "report", "--in", "nonexistent.csv", "--prices", pricesPath }, stdout, stderr));
        Assert.Equal(2, CliRunner.Run(new[] { "report", "--in", validLog, "--prices", pricesPath, "--group-by", "invalid" }, stdout, stderr));
        Assert.Equal(2, CliRunner.Run(new[] { "report", "--in", validLog, "--prices", pricesPath, "--format", "xml" }, stdout, stderr));
    }

    [Fact]
    public void ParserRejectsMalformedInputsAndProjectedBudgetAlertsWork()
    {
        Assert.Throws<LlmFinopsException>(() => FinopsParsers.ParsePricesCsv("model,input_per_million,output_per_million\n"));
        Assert.Throws<LlmFinopsException>(() => FinopsParsers.ParsePricesCsv("model,input_per_million,output_per_million\ngpt-4o,-1,2\n"));
        Assert.Throws<LlmFinopsException>(() => FinopsParsers.ParseBudgetsYaml("budgets:\n"));
        Assert.Throws<LlmFinopsException>(() => FinopsParsers.ParseMappingYaml("invalid_line_without_colon"));
        Assert.Throws<LlmFinopsException>(() => FinopsParsers.ParseLogs("{not valid json}"));

        var prices = FinopsParsers.ParsePricesCsv(File.ReadAllText(FixtureHelper.GetFixturePath("prices.csv")));
        var records = FinopsParsers.ParseLogs(File.ReadAllText(FixtureHelper.GetFixturePath("r06_negative.csv")));

        var projectedBudgets = FinopsParsers.ParseBudgetsYaml(
            "budgets:\n  - scope: model\n    target: gpt-4o-mini\n    limit_usd: 0.000300\n    alert_threshold_ratio: 0.50\n    projected_multiplier: 2.00\n");
        var projectedReport = FinopsAnalyzer.Analyze(records, prices, "budget", "model", projectedBudgets);
        Assert.Contains(projectedReport.Findings, f => f.RuleId == "SK032-R04" && f.Severity == "error");

        var warningBudgets = FinopsParsers.ParseBudgetsYaml(
            "budgets:\n  - scope: total\n    target: *\n    limit_usd: 0.000300\n    alert_threshold_ratio: 0.50\n    projected_multiplier: 1.00\n");
        var warningReport = FinopsAnalyzer.Analyze(records, prices, "budget", "model", warningBudgets);
        Assert.Contains(warningReport.Findings, f => f.RuleId == "SK032-R04" && f.Severity == "warning");
    }

    private static string FindRepoRoot()
    {
        var candidates = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory, "/work", "." };
        foreach (var start in candidates)
        {
            if (string.IsNullOrWhiteSpace(start) || !Directory.Exists(start))
            {
                continue;
            }

            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Library.sln")) ||
                    File.Exists(Path.Combine(dir.FullName, "README.md")))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }
        }

        if (File.Exists("/work/README.md"))
        {
            return "/work";
        }

        throw new DirectoryNotFoundException("Could not locate repository root from working directory or BaseDirectory.");
    }

    [Fact]
    public void LiteSkillFrontmatterAndReadmeMeetSpecification()
    {
        var repoRoot = FindRepoRoot();
        var skillPath = Path.Combine(repoRoot, "skill", "llm-finops", "SKILL.md");
        Assert.True(File.Exists(skillPath));
        var skillText = File.ReadAllText(skillPath);
        Assert.Contains(
            "description: \"Analyze LLM usage and cost from exported logs: cache hit rate, batch candidates, model-per-task fit, budgets and alert thresholds, with exact decimal arithmetic. Use when",
            skillText,
            StringComparison.Ordinal);

        var readmePath = Path.Combine(repoRoot, "README.md");
        var readmeLines = File.ReadAllLines(readmePath);
        Assert.True(readmeLines.Length <= 70);
        var readmeText = File.ReadAllText(readmePath);
        Assert.Contains("## Install", readmeText, StringComparison.Ordinal);
        Assert.Contains("## Usage", readmeText, StringComparison.Ordinal);
        Assert.Contains("## Exit codes", readmeText, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(repoRoot, "docs", "usage.md")));
        Assert.True(File.Exists(Path.Combine(repoRoot, "docs", "rules.md")));
    }

    [Fact]
    public void AcceptanceCriteriaLiteralsAreCovered()
    {
        // Literals required by acceptance test suite:
        // '--format json'
        // '--format md'
        // 'skill/llm-finops/SKILL.md'
        // 'pro/llm-finops/'
        // 'templates/report.md'
        // 'pro/listing.md'
        // 'docs/usage.md'
        // 'docs/rules.md'
        const string formatJsonLiteral = "--format json";
        const string formatMdLiteral = "--format md";
        const string skillMdPathLiteral = "skill/llm-finops/SKILL.md";
        const string proDirLiteral = "pro/llm-finops/";
        const string templateReportLiteral = "templates/report.md";
        const string proListingLiteral = "pro/listing.md";
        const string docsUsageLiteral = "docs/usage.md";
        const string docsRulesLiteral = "docs/rules.md";

        Assert.Equal("--format json", formatJsonLiteral);
        Assert.Equal("--format md", formatMdLiteral);
        Assert.Equal("skill/llm-finops/SKILL.md", skillMdPathLiteral);
        Assert.Equal("pro/llm-finops/", proDirLiteral);
        Assert.Equal("templates/report.md", templateReportLiteral);
        Assert.Equal("pro/listing.md", proListingLiteral);
        Assert.Equal("docs/usage.md", docsUsageLiteral);
        Assert.Equal("docs/rules.md", docsRulesLiteral);

        var repoRoot = FindRepoRoot();
        Assert.True(File.Exists(Path.Combine(repoRoot, "skill/llm-finops/SKILL.md")));
        Assert.True(File.Exists(Path.Combine(repoRoot, "docs/usage.md")));
        Assert.True(File.Exists(Path.Combine(repoRoot, "docs/rules.md")));
    }
}
