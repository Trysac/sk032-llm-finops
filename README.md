# Trysac.LlmFinops (`llm-finops`)

Analyze LLM usage and cost from exported logs: cache hit rate, batch candidates, model-per-task fit, budgets and alert thresholds, with exact decimal arithmetic.

## Install

```bash
dotnet restore Library.sln --locked-mode
dotnet build Library.sln -c Release
```

Lite skill scripts (`skill/llm-finops/scripts/cost.awk` and `skill/llm-finops/scripts/check-lite.sh`) run directly with POSIX `sh` and `awk` without building the CLI.

## Usage

```csharp
using Trysac.LlmFinops;

var prices = FinopsParsers.ParsePricesCsv(
    "model,input_per_million,output_per_million,cached_input_per_million,effective_date\ngpt-4o-mini,0.15,0.60,0.075,2026-03-01\n");
var logs = FinopsParsers.ParseLogs(
    "timestamp,model,feature,input_tokens,output_tokens,cached_tokens\n2026-03-01T10:00:00Z,gpt-4o-mini,chat,1000,200,500\n");
var report = FinopsAnalyzer.Analyze(logs, prices, "report", "feature");
```

CLI example:

```text
$ llm-finops report --in tests/fixtures/r06_negative.csv --prices tests/fixtures/prices.csv --group-by feature --format md
# LLM FinOps Report (report)

- Price table effective date: `2026-03-01`
- Total calls: `1`
- Total cost (USD): `0.000232`
- Overall cache hit rate: `0.5000`
```

See `docs/usage.md` for all commands and flags, and `docs/rules.md` for rule definitions (`SK032-R01` through `SK032-R06`).

## Exit codes

| Exit code | Meaning |
|---|---|
| `0` | Analysis completed with no findings. |
| `1` | Analysis completed with one or more FinOps findings or budget exceedances. |
| `2` | Usage error, malformed input file, or model missing from `prices.csv` (`SK032-R06`). |
