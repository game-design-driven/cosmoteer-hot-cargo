#!/usr/bin/env bash
# Exercise the same paginated API reader as the scheduler, release and status scripts.
set -euo pipefail
cd "$(dirname "$0")/.."
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
export PATH="$tmp:$PATH"
cat > "$tmp/gh" <<'STUB'
#!/usr/bin/env bash
[[ "$*" == 'api --paginate repos/org/repo/commits/sha/check-runs?filter=all&per_page=100' ]] || exit 2
cat
exit "${api_exit:-0}"
STUB
chmod +x "$tmp/gh"
latest() { scripts/ci-latest-checks.sh org/repo sha; }
success='{"id":1,"name":"full-suite","status":"completed","conclusion":"success","completed_at":"2026-12-01"}'
page() { printf '{"check_runs":[%s]}\n' "$1"; }
page '' | latest | jq -e '. == {}' >/dev/null
page "$success" | latest | jq -e '."full-suite" == {status:"completed",conclusion:"success",at:"2026-12-01"}' >/dev/null
for conclusion in failure cancelled success null; do
  status=completed
  if [[ "$conclusion" == null ]]; then status=queued; fi
  newer="$(jq -c --arg status "$status" --arg result "$conclusion" '.id=2 | .status=$status | .conclusion=(if $result=="null" then null else $result end) | .completed_at=null' <<<"$success")"
  old="$(page "$success")"
  new="$(page "$newer,"'{"id":3,"name":"full-suite","conclusion":"skipped"},{"id":4,"name":"build","status":"completed","conclusion":"success"}')"
  for order in "$old $new" "$new $old"; do
    latest <<<"$order" | jq -e --arg result "$conclusion" --arg status "$status" '
      .build.conclusion=="success" and ."full-suite".status==$status and (."full-suite".conclusion|tostring)==$result' >/dev/null
  done
done
if page "$success" | api_exit=1 latest >/dev/null; then exit 1; fi
for bad in '' '{}' 'invalid' '{"check_runs":[{}]}'; do
  if latest <<<"$bad" >/dev/null 2>&1; then exit 1; fi
done
echo "test-ci-latest-checks: ok"
