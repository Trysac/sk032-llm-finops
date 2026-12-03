# Architecture

## Overview

`Trysac.LlmFinops` is a deterministic, zero-dependency C# library and CLI for offline LLM FinOps log analysis.

## Components

1. **`Models.cs`**: Immutable records (`LogRecord`, `ModelPrice`, `PriceTable`, `BudgetRule`, `FieldMapping`, `Finding`, `CostBreakdown`, `ScenarioSimulation`, `AnalysisReport`).
2. **`FinopsParsers.cs`**: Bounded, deterministic parsers for CSV/JSONL usage logs, dated CSV price tables, YAML field mappings, and YAML budget definitions. Enforces `MaxInputCharacters` (`10,000,000`) and `MaxRows` (`100,000`).
3. **`FinopsAnalyzer.cs`**: Pure analysis engine using `System.Decimal` with `MidpointRounding.ToEven` to evaluate per-call cost, dimensional breakdowns (`feature`, `model`, `day`), scenario simulations, and rules `SK032-R01` through `SK032-R06`.
4. **`ReportFormatter.cs`**: Deterministic JSON and Markdown serializer with LF line endings and invariant decimal formatting.
5. **`CliRunner.cs`**: Stream-injected CLI entry point supporting `report`, `savings`, and `budget` commands with exit codes `0`, `1`, and `2`.
