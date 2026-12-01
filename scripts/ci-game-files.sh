#!/usr/bin/env bash
# Puts the game files of the checkout .game (the private game references) on an ext4 folder with case folding, and links .game to it.
# Windows and macOS ignore letter case in file names, and the vanilla rules rely on that (for example <tractor_Beam.rules> for
# tractor_beam.rules). Run it in the folder that holds .game (the repo is next to it, so the scripts find ../.game).
# Called by: .github/workflows/check.yml (the game test shards and the content check of a pull request).
set -euo pipefail
[[ -d .game/Bin ]] || { echo "ci-game-files: no .game/Bin in $(pwd)" >&2; exit 1; }
truncate -s 2G "$RUNNER_TEMP/game.img"
mkfs.ext4 -q -O casefold "$RUNNER_TEMP/game.img"
sudo mkdir /mnt/game
sudo mount -o loop "$RUNNER_TEMP/game.img" /mnt/game
sudo chown "$(id -u):$(id -g)" /mnt/game
mkdir /mnt/game/files
chattr +F /mnt/game/files
cp -a .game/Bin .game/Data .game/StandardMods /mnt/game/files/
rm -rf .game
ln -s /mnt/game/files .game
