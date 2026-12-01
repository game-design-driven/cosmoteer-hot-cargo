#!/usr/bin/env bash
# Spec 2654: writes tools/content-check/GameIds.g.cs, the game IDs of the game in ../.game, from a headless sim start.
# Run it after a game update (hot-cargo-game-update) and after a change to the rules that adds IDs. The game test content-check
# fails when the committed copy is stale.
set -euo pipefail
cd "$(dirname "$0")/.."
save="$(mktemp -d)"
script="$save/script.txt"
printf 'quit\n' > "$script"
# The game writes the IDs at load, before any content compiles, so a content error in this tree does not stop the copy.
SIM_SAVE="$save" tools/headless-sim/run.sh autotest "$script" > "$save/run.log" 2>&1 || true
[[ -f "$save/Mods/hot_cargo/content-sdk/GameIds.g.cs" ]] || { tail -30 "$save/run.log"; exit 1; }
cp "$save/Mods/hot_cargo/content-sdk/GameIds.g.cs" tools/content-check/GameIds.g.cs
rm -rf "$save"
echo "content-ids: wrote tools/content-check/GameIds.g.cs"
