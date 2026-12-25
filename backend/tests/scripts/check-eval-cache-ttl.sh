#!/usr/bin/env bash
set -euo pipefail

# Read committed metadata even when the index is clean.
cd "$(git rev-parse --show-toplevel)"
entries=$(git ls-tree -r --name-only HEAD -- backend/tests/eval-cache)
failures=0
while IFS= read -r entry; do
    [[ "$entry" == */entry.json ]] || continue
    metadata=$(git show "HEAD:$entry")
    if ! grep -Eq '"expiration"[[:space:]]*:[[:space:]]*"9999-12-31T' <<< "$metadata"; then
        echo "Invalid or missing expiration in $entry. Set the expiry to 9999-12-31." >&2
        failures=$((failures + 1))
    fi
done <<< "$entries"

if (( failures > 0 )); then
    echo "$failures committed eval entries have invalid expiration dates." >&2
    exit 1
fi
