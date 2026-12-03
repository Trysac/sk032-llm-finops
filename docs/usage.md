# CLI and Library Usage (`llm-finops`)

`llm-finops` is a deterministic offline analyzer for exported LLM usage logs (CSV and JSONL). It computes exact decimal costs from a user-provided dated price table (`prices.csv`) without network calls or environment variable reads.

## Commands

### 1. Cost and Cache Report (`report`)

Aggregates usage, cache hit rates, and exact decimal cost by `feature`, `model`, or `day`:

```bash
llm-finops report --in logs.csv --prices prices.csv --group-by feature --format md
llm-finops report --in logs.jsonl --prices prices.csv --mapping mapping.yaml --group-by model --format json
```

### 2. Savings Recommendations (`savings`)

Evaluates optimization rules (`SK032-R01`, `SK032-R02`, `SK032-R03`, `SK032-R05`, `SK032-R06`) and simulates scenario savings:

```bash
llm-finops savings --in logs.csv --prices prices.csv --format md
```

### 3. Budget and Alert Evaluation (`budget`)

Checks actual and projected spend against `budgets.yaml` (`SK032-R04`):

```bash
llm-finops budget --in logs.csv --prices prices.csv --budgets budgets.yaml --format json
```

## Flags

| Flag | Description | Default |
|---|---|---|
| `--in <path>` | Path to exported LLM usage logs (`.csv` or `.jsonl`). | Required |
| `--prices <path>` | Path to dated model pricing table (`.csv`). | Required |
| `--budgets <path>` | Path to budget rules (`.yaml`), required for `budget`. | Optional |
| `--mapping <path>` | Path to field mapping alias file (`.yaml`). | Optional |
| `--group-by <dim>` | Grouping dimension: `feature`, `model`, or `day`. | `feature` |
| `--format <fmt>` | Output format: `json` or `md`. | `md` |
| `--allow-unpriced` | Report `SK032-R06` with exit code `1` instead of `2`. | `false` |

## Exit codes

- `0`: No findings emitted.
- `1`: One or more FinOps findings emitted (including exceeded budgets).
- `2`: Invalid CLI arguments, unreadable/malformed input files, or a log model missing from `prices.csv` (`SK032-R06`).
