# Deterministic Offline LLM FinOps Analysis with Exact Decimal Arithmetic

Status: accepted (generated, pending human review)

## Context

Engineering teams need to attribute LLM token spend by feature, model, and day, detect prompt cache misses, identify Batch API and model right-sizing opportunities, and enforce budgets without floating-point drift or external network dependencies.

## Decision

Implement a zero-dependency C# analysis engine (`FinopsParsers`, `FinopsAnalyzer`, `ReportFormatter`, `CliRunner`) using `System.Decimal` with `MidpointRounding.ToEven`, paired with POSIX `sh`/`awk` scripts for the Lite skill.

## Consequences

All cost calculations, scenario simulations, and JSON/Markdown outputs are byte-identical across runs, enforce strict size limits, require zero external packages, and operate completely offline.
