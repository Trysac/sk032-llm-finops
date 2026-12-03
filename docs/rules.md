# LLM FinOps Rules (`SK032-R01` – `SK032-R06`)

Every rule uses exact `decimal` arithmetic (`MidpointRounding.ToEven`) and deterministic sorting.

## SK032-R01 — Low Prompt Cache Hit Rate on Repeated Prefixes

- **What**: Detects features where at least 2 calls share a non-empty `prompt_prefix` and the feature's overall cache hit rate (`cached_tokens / input_tokens`) is below `30%` (`0.30`).
- **Why**: Large system instructions, few-shot examples, and RAG context blocks billed repeatedly at full input token rates inflate spend when dynamic tokens are placed ahead of static prefixes.
- **Fix**: Place static system prompts, tool schemas, and shared context at the very beginning of the prompt and enable provider prompt caching.
- **Heuristic caveat**: Very short prompts below the provider's minimum cacheable token threshold (typically 1,024 tokens) cannot be cached even if prefixes match.

## SK032-R02 — Non-Interactive Calls Suitable for Batch API

- **What**: Detects calls marked `interactive=false`, off-peak background jobs (`00:00`–`05:59` UTC with `latency_ms >= 1500`), or batch/nightly/digest/backfill features billed at synchronous API rates.
- **Why**: Asynchronous batch endpoints typically provide a 50% cost discount on both input and output tokens without affecting user-facing latency.
- **Fix**: Route asynchronous queues, nightly summaries, and offline evaluations to the provider's Batch API.
- **Heuristic caveat**: Workloads with strict sub-minute SLA requirements cannot use asynchronous batch queues even if they run at night.

## SK032-R03 — Expensive Model Used for Short and Simple Responses

- **What**: Detects frontier/expensive models (`input_per_million >= 2.00` or `output_per_million >= 8.00`) used on features where average output is `<= 60` tokens and maximum output is `<= 100` tokens.
- **Why**: Routing intent classification, boolean extraction, or short label generation to a frontier model often costs 10x–20x more than a compact model with identical accuracy.
- **Fix**: Benchmark and route short classification or extraction features to a smaller model tier (for example `gpt-4o-mini`) or a fine-tuned small model.
- **Heuristic caveat**: Some short-output tasks (such as high-stakes medical or legal reasoning returning a short verdict) genuinely require frontier reasoning depth.

## SK032-R04 — Budget Exceeded or Projected to Be Exceeded

- **What**: Compares actual spend and projected spend (`actual_spend * projected_multiplier`) for a `feature`, `model`, `day`, or `total` scope against `limit_usd` and `alert_threshold_ratio` in `budgets.yaml`.
- **Why**: Without per-feature and daily budget guardrails, a single runaway prompt loop or traffic spike goes unnoticed until the monthly invoice arrives.
- **Fix**: Configure hard rate/spend caps per feature, alert at 80% of budget, and degrade gracefully to cheaper models when thresholds are crossed.
- **Heuristic caveat**: Linear spend projections (`projected_multiplier`) can overestimate full-period cost if the exported log captures a temporary burst window.

## SK032-R05 — Retries Paying for Duplicate Tokens

- **What**: Detects log entries with `attempt > 1` or duplicate `request_id` identifiers that re-send and re-pay for prompt and completion tokens.
- **Why**: Client timeouts, naive retry loops, or unvalidated JSON outputs that trigger full-prompt retries multiply token spend linearly.
- **Fix**: Use structured outputs / schema enforcement, increase client read timeouts for long generations, and cache partial responses.
- **Heuristic caveat**: Legitimate user-initiated regenerations sharing a parent conversation ID should use distinct `request_id` values so they are not flagged as automatic retries.

## SK032-R06 — Model Missing from Pricing Table

- **What**: Flags any model identifier present in the usage logs that has no row in the user's `prices.csv`.
- **Why**: Silent fallback to `$0.00` or guessed prices hides real spend and corrupts financial reports.
- **Fix**: Add an explicit dated pricing row for the model in `prices.csv`.
- **Heuristic caveat**: Provider model aliases (for example dated snapshot suffixes) must match the identifier in `prices.csv` or be normalized during export.
