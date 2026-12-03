# Project record

## Objective

Analyze LLM usage and cost from exported logs: cache hit rate, batch candidates, model-per-task fit, budgets and alert thresholds, with exact decimal arithmetic

## Scope

- In scope: the public API documented in [README.md](../README.md), documented and tested.
- Out of scope: anything that needs dependencies or I/O without an accepted ADR.

## Timeline

| Date | Event |
|---|---|
| 2026 | Repository created from the factory utility template. |

## Effort metrics

Measured values only; a value that has not been measured stays "pending measurement".

| Metric | Value |
|---|---|
| Tokens (input / output) | 4439446 / 112071 |
| Hours (human) | pending measurement |
| Cost (USD) | 3.2247 |

## Factory run sk032 (measured from API usage)

| Date (UTC) | Phase | Model | Batch | Input | Output | Cache write | Cache read | Cost (USD) |
|---|---|---|---|---|---|---|---|---|
| 2026-12-03 | generation | google/gemini-4-argon | yes | 7032 | 13425 | 0 | 0 | 0.2966 |
| 2026-12-03 | fix-1 | google/gemini-3.8-flash | no | 156121 | 863 | 0 | 506892 | 0.1583 |
| 2026-12-03 | fix-2 | google/gemini-3.8-flash | no | 409642 | 807 | 0 | 236904 | 0.3280 |
| 2026-12-03 | generation | google/gemini-4-argon | yes | 7032 | 49832 | 0 | 0 | 1.0248 |
| 2026-12-03 | generation | google/gemini-4-argon | yes | 2054 | 39554 | 0 | 5032 | 0.8003 |
| 2026-12-03 | fix-1 | google/gemini-3.8-flash | no | 120376 | 1398 | 0 | 677308 | 0.1463 |
| 2026-12-03 | fix-2 | google/gemini-3.8-flash | no | 137383 | 1642 | 0 | 694087 | 0.1612 |
| 2026-12-03 | fix-3 | google/gemini-3.8-flash | no | 72111 | 802 | 0 | 411433 | 0.0879 |
| 2026-12-03 | fix-4 | google/gemini-3.8-flash | no | 94648 | 1367 | 0 | 230408 | 0.0934 |
| 2026-12-03 | audit | google/gemini-3.8-flash | no | 101375 | 665 | 0 | 547129 | 0.1196 |
| 2026-12-03 | docs | google/gemini-3.1-flash-lite | no | 22479 | 1716 | 0 | 0 | 0.0082 |

Total: $3.2247. Prices: vertex line, as measured by its adapter. Providers serve the current version of each model id, so the date tells which version answered; versions, launch stages and price sources per line are in the factory's model register (docs/MODELS.md).
