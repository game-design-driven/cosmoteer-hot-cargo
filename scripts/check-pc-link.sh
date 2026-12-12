#!/usr/bin/env bash
# Checks the link to the real PC (pc in scripts/pc.sh): who runs the scripts there, the exit code and stderr, random bytes up
# through stdin, and a small and a large tar.exe download through PowerShell. It starts no game and touches no slot.
# The large download fails while the kitshn bug of the cut-off guard (PC_CUT_GUARD in pc.sh) lasts; once it passes, delete
# the guard. scripts/test-pc-suite.sh checks the Mac side with no PC.
# Usage: check-pc-link.sh   exit code 0 when all checks hold, 1 when one fails, 3 when kitshn refuses the calls (pc).
# Called by: by hand, after a change to pc in pc.sh or a kitshn update (hot-cargo-testing, Infrastructure failures).
set -uo pipefail
cd "$(dirname "$0")/.."
source scripts/pc.sh
set +e
exec < /dev/null
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
FAILED=0
check() { if eval "$2"; then echo "  ok   $1"; else echo "  FAIL $1"; FAILED=1; fi; }

echo "== the PC $PC_MACHINE runs the scripts as:"
pc '"user " + $env:USERNAME; "home " + $env:USERPROFILE; "session " + (Get-Process -Id $PID).SessionId; "powershell " + $PSVersionTable.PSVersion' | tr -d '\r'
rc=${PIPESTATUS[0]}
[[ $rc -ne 3 ]] || exit 3
check "a plain call" '[[ $rc == 0 ]]'

OUT="$(pc '"out"; [Console]::Error.WriteLine("err"); exit 7' 2> "$T/err")"; rc=$?
check "the exit code, stdout and stderr of the script" '[[ $rc == 7 && "$(tr -d "\r" <<<"$OUT")" == out && "$(tr -d "\r" < "$T/err")" == err ]]'

head -c 3000000 /dev/urandom > "$T/data"
start=$SECONDS
OUT="$(pc '[BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([Console]::OpenStandardInput())).Replace("-", "").ToLower()' < "$T/data")"
rc=$?
check "3 MB of random bytes up through stdin, byte for byte ($((SECONDS - start)) s)" \
  '[[ $rc == 0 && "$(tr -d "\r" <<<"$OUT")" == "$(shasum -a 256 < "$T/data" | cut -d" " -f1)" ]]'

# download <file in the game's Bin folder> <note>: tar.exe through PowerShell, checked against the PC's own SHA-256.
download() {
  local file="$1" start=$SECONDS rc want
  pc 'tar.exe -cf - -C "'"$PC_GAME_DIR"'\Bin" '"$file" | tar -xf - -C "$T"
  rc=${PIPESTATUS[0]}
  want="$(pc '(Get-FileHash "'"$PC_GAME_DIR\\Bin\\$file"'" -Algorithm SHA256).Hash.ToLower()' | tr -d '\r')"
  check "tar.exe through PowerShell: $file, byte for byte ($((SECONDS - start)) s)$2" \
    '[[ $rc == 0 && -n "$want" && "$(shasum -a 256 "$T/$file" 2>/dev/null | cut -d" " -f1)" == "$want" ]]'
}
download Cosmoteer.deps.json ""
download Cosmoteer.dll "; it fails while the kitshn bug of PC_CUT_GUARD in pc.sh lasts"

if [[ $FAILED -eq 0 ]]; then echo "== pc link check: all checks hold"; else echo "== pc link check: FAILED"; fi
exit $FAILED
