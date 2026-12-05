---
name: llm-finops
description: "Analyze LLM usage and cost from exported logs: cache hit rate, batch candidates, model-per-task fit, budgets and alert thresholds, with exact decimal arithmetic. Use when a team needs to cut or forecast LLM API spend from exported usage logs."
metadata:
  version: "1.0.0"
---

# LLM FinOps Lite Skill (`llm-finops`)

Guide the agent to inspect exported LLM usage logs and user-supplied dated model price tables to pinpoint token waste, prompt cache misses, batch candidates, oversized models, and budget overruns.

## When to Use

- "Analyze the LLM spend in this exported log"
- "Are we taking advantage of prompt caching?"
- "Which tasks can move to Batch API or a cheaper model?"
- "Define budgets and alert thresholds per feature"

## When NOT to use

- Cloud infrastructure spend (compute, storage, commitments): use finops-savings-plan or iac-cost-impact-review.
- Pricing your own SaaS product: use saas-pricing-unit-economics.
- Real-time budget enforcement: the skill analyzes exported logs and proposes thresholds; it does not block requests.
- A cost spike happening now: triage with llm-incident-runbook, then analyze here.
- Usage data without token counts or model names: the cost math needs both; export richer logs first.

## Agent Flow

1. Identify the exported log columns (`timestamp,model,feature,input_tokens,output_tokens,cached_tokens,latency_ms,prompt_prefix,interactive,attempt,request_id`).
2. Load the user's dated price table (`prices.csv` with `model,input_per_million,output_per_million,cached_input_per_million,batch_discount_ratio,effective_date`).
3. Run the Lite awk cost and rule analyzer without compiling any binary:
   ```sh
   sh skill/llm-finops/scripts/check-lite.sh logs.csv prices.csv
   ```
   or invoke `awk` directly:
   ```sh
   awk -f skill/llm-finops/scripts/cost.awk prices.csv logs.csv
   ```
4. Review the checklist in `skill/llm-finops/references/savings-checklist.md` with the user and prioritize low-risk savings.

## Exit Codes

- `0`: No FinOps findings detected.
- `1`: One or more FinOps findings emitted (`file:line: RULE message`).
- `2`: Usage error or missing/unpriced model in `prices.csv`.
