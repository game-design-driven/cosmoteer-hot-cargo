#!/usr/bin/env bash
# Assemble the rules mod folder from mod/ into $1.
# - mod.rules = mod/mod.header.rules + an Actions list made of every mod/<area>/actions.rules.
# - strings/en.rules = mod/strings/en.rules + every mod/<area>/strings.en.rules.
# Areas own separate files, so parallel work never edits the same file.
# Each actions.rules holds only Action objects { ... }, without an outer list.
# Exit code non-zero when a step fails. Called by: stage.sh and package.sh.
set -euo pipefail
SRC="$(cd "$(dirname "$0")/../mod" && pwd)"
OUT="$1"
mkdir -p "$OUT"
# The C# of mod/content compiles into HotCargo.dll (spec 2652), so the mod folder holds no source.
rsync -a --exclude 'mod.header.rules' --exclude 'actions.rules' --exclude 'strings.en.rules' --exclude '/content/**.cs' "$SRC/" "$OUT/"
{
  cat "$SRC/mod.header.rules"
  echo
  echo "Actions"
  echo "["
  find "$SRC" -mindepth 2 -name actions.rules | sort | while read -r f; do
    echo "	// ---- ${f#$SRC/}"
    cat "$f"
    echo
  done
  echo "]"
} > "$OUT/mod.rules"
{
  cat "$SRC/strings/en.rules"
  find "$SRC" -mindepth 2 -name strings.en.rules | sort | while read -r f; do
    echo "// ---- ${f#$SRC/}"
    cat "$f"
    echo
  done
} > "$OUT/strings/en.rules"
