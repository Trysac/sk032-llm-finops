#!/bin/sh
set -eu

if [ "$#" -lt 2 ]; then
    echo "usage: check-lite.sh <logs.csv> <prices.csv>" >&2
    exit 2
fi

log_file="$1"
price_file="$2"
script_dir=$(dirname "$0")

if [ ! -f "$log_file" ] || [ ! -f "$price_file" ]; then
    echo "error: input file or price file not found" >&2
    exit 2
fi

awk -f "$script_dir/cost.awk" "$price_file" "$log_file"
