# LLM FinOps Savings Checklist (Lite)

## 1. Prompt Cache Optimization (`SK032-R01`)

- [ ] Place static system instructions, tool definitions, and shared reference documents at the start of every prompt.
- [ ] Move per-request timestamps, user IDs, and dynamic query text to the end of the prompt.
- [ ] Verify cache hit rate (`cached_tokens / input_tokens`) reaches at least 30% on features with repeated prefixes.

## 2. Asynchronous Batch API (`SK032-R02`)

- [ ] Identify nightly summaries, digests, backfills, and offline evaluations (`interactive=false`).
- [ ] Move non-interactive jobs to Batch API endpoints for a 50% token discount.

## 3. Model-per-Task Right-Sizing (`SK032-R03`)

- [ ] Flag frontier models (`input_per_million >= 2.00` or `output_per_million >= 8.00`) generating short outputs (`<= 60` tokens on average).
- [ ] Evaluate compact models on classification, routing, and tagging tasks.

## 4. Retry and Budget Hygiene (`SK032-R04`, `SK032-R05`, `SK032-R06`)

- [ ] Eliminate duplicate retry calls (`attempt > 1` or duplicate `request_id`).
- [ ] Keep every active model listed in `prices.csv` with an explicit `effective_date`.
