# POSIX awk script for llm-finops Lite: computes exact integer micro-dollar costs per model and checks SK032-R01 and SK032-R06
BEGIN {
    file_index = 0
    findings = 0
    unpriced = 0
    total_micro_usd = 0
    price_date = "unknown"
}

FNR == 1 {
    file_index++
    next
}

file_index == 1 {
    gsub(/\r/, "", $0)
    if ($0 == "") next
    n = split($0, pcols, ",")
    m = pcols[1]
    in_rate[m] = pcols[2] + 0
    out_rate[m] = pcols[3] + 0
    cache_rate[m] = (n >= 4 && pcols[4] != "") ? (pcols[4] + 0) : (in_rate[m] * 0.25)
    if (n >= 6 && pcols[6] != "") {
        price_date = pcols[6]
    }
    has_price[m] = 1
    next
}

file_index == 2 {
    gsub(/\r/, "", $0)
    if ($0 == "") next
    log_file = FILENAME
    n = split($0, lcols, ",")
    model = lcols[2]
    feature = lcols[3]
    in_tok = lcols[4] + 0
    out_tok = lcols[5] + 0
    cached_tok = (n >= 6 && lcols[6] != "") ? (lcols[6] + 0) : 0
    prefix = (n >= 8) ? lcols[8] : ""

    if (!(model in has_price)) {
        printf "%s:%d: SK032-R06 Model '%s' has no price entry in prices.csv (effective %s)\n", log_file, FNR, model, price_date
        unpriced = 1
        findings++
        next
    }

    uncached_tok = in_tok - cached_tok
    if (uncached_tok < 0) uncached_tok = 0
    call_cost = (uncached_tok * in_rate[model] + cached_tok * cache_rate[model] + out_tok * out_rate[model]) / 1000000.0
    model_cost[model] += call_cost
    model_calls[model]++
    total_micro_usd += call_cost

    feat_in[feature] += in_tok
    feat_cached[feature] += cached_tok
    if (!(feature in feat_line)) feat_line[feature] = FNR
    if (prefix != "") {
        key = feature ":" prefix
        prefix_count[key]++
        if (prefix_count[key] >= 2) {
            feat_repeated[feature] = 1
        }
    }
}

END {
    printf "price_date: %s\n", price_date
    for (m in model_calls) {
        printf "model %s: calls=%d cost_usd=%.6f\n", m, model_calls[m], model_cost[m]
    }
    printf "total_cost_usd: %.6f\n", total_micro_usd

    for (f in feat_in) {
        if (feat_in[f] > 0 && (f in feat_repeated)) {
            ratio = feat_cached[f] / feat_in[f]
            if (ratio < 0.30) {
                printf "%s:%d: SK032-R01 Feature '%s' has cache hit rate %.2f%% (< 30.00%%) with repeated prefixes\n", log_file, feat_line[f], f, ratio * 100.0
                findings++
            }
        }
    }

    if (unpriced > 0) {
        exit 2
    }
    if (findings > 0) {
        exit 1
    }
    exit 0
}
