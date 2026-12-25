#!/usr/bin/env bash
# Check that a local edit to the client fails the drift gate. The exit trap
# restores the original barrel after the check.
set -euo pipefail

SENTINEL="// drift-gate-positive-failure-test-sentinel"
# The generator leaves the barrel alone, so the sentinel should survive generation.
TARGET="src/app/api/generated/index.ts"

# Resolve the directory containing this script so the script works
# regardless of where `npm run` invokes it from.
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
FRONTEND_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"

# Preserve unstaged changes on success, failure and interruption.
backup=$(mktemp) || exit 1
cp "$FRONTEND_DIR/$TARGET" "$backup" || exit 1
cleanup() {
  cp "$backup" "$FRONTEND_DIR/$TARGET" || exit 1
  unlink "$backup"
}
trap cleanup EXIT
trap 'exit 1' INT TERM HUP

echo "[test-codegen-drift] Appending sentinel to ${TARGET}"
printf '\n%s\n' "${SENTINEL}" >> "${FRONTEND_DIR}/${TARGET}"

cd "$FRONTEND_DIR"
npm run codegen
status=0
diff_output=$(git diff --no-color --exit-code -- "$TARGET") || status=$?
if [[ $status != 1 ]] || ! grep -Fxq "+$SENTINEL" <<< "$diff_output"; then
  echo "Expected a diff with the added sentinel." >&2
  exit 1
fi
echo "Codegen succeeded and the diff contains the sentinel."
