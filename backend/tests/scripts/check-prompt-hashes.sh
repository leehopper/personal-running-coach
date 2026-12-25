#!/usr/bin/env bash
set -euo pipefail

# The test suite compares each YAML file with this manifest before replay.
# Hash raw bytes in filename order. Keep the two spaces before each filename.
# Use --write only when updating the corresponding eval fixtures.
export LC_ALL=C

SCRIPT_DIR="$(dirname "$(realpath "$0")")"
BACKEND_DIR="$(realpath "$SCRIPT_DIR/../..")"
PROMPTS_DIR="$BACKEND_DIR/src/RunCoach.Api/Prompts"
MANIFEST="$PROMPTS_DIR/.prompt-hashes.sha256"

# Normalize the hash tool across platforms: sha256sum (Linux) vs shasum (macOS).
if command -v sha256sum >/dev/null 2>&1; then
    HASH_CMD=(sha256sum)
elif command -v shasum >/dev/null 2>&1; then
    HASH_CMD=(shasum -a 256)
else
    echo "ERROR: neither sha256sum nor shasum is available." >&2
    exit 1
fi

# Emits the canonical manifest text to stdout (no trailing-newline guarantee from
# command substitution callers; the --write branch re-appends one).
compute_manifest() {
    (
        cd "$PROMPTS_DIR"
        # C-locale glob expansion is ordinal-sorted, matching the C# StringComparer.Ordinal backstop.
        for yaml in *.yaml; do
            "${HASH_CMD[@]}" "$yaml"
        done
    )
}

ACTUAL="$(compute_manifest)"

if [ "${1:-}" = "--write" ]; then
    printf '%s\n' "$ACTUAL" > "$MANIFEST"
    echo "Wrote prompt-hash manifest: $MANIFEST"
    exit 0
fi

if [ ! -f "$MANIFEST" ]; then
    echo "ERROR: missing prompt manifest ($MANIFEST)" >&2
    echo "Fix: run backend/tests/scripts/rerecord-eval-cache.sh" >&2
    exit 1
fi

EXPECTED="$(cat "$MANIFEST")"

if [ "$ACTUAL" != "$EXPECTED" ]; then
    echo "ERROR: a prompt under Prompts/ changed but the eval cache was not re-recorded." >&2
    echo "The committed eval cache no longer matches the prompt contents." >&2
    echo "Fix: run backend/tests/scripts/rerecord-eval-cache.sh" >&2
    exit 1
fi

echo "Prompt-hash manifest is in sync."
