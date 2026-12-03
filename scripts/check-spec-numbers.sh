#!/usr/bin/env bash
# The spec requirement ID rules (tools/spec_refs.py check): unique section numbers and requirement IDs,
# new requirements use their file's S<section>-<n> prefix (plain numbers are frozen for legacy requirements),
# and no reference names a requirement that does not exist.
# Each problem line says how to fix it. Runs in CI (check.yml job spec-numbers, and pr-text through scripts/check-rules.sh).
# Exit code 1 when a rule breaks.
set -euo pipefail
cd "$(dirname "$0")/.."
exec python3 tools/spec_refs.py check
