#!/usr/bin/env bash
# One row per check, independent of page order. A skipped job gives no evidence.
# Pending or cancelled checks supersede earlier passes. A lookup failure must never authorize release.
set -euo pipefail
repo="${1:?repository}" sha="${2:?commit}"
gh api --paginate "repos/$repo/commits/$sha/check-runs?filter=all&per_page=100" |
  jq -es '
    if length == 0 then error("no check response") else . end |
    # Check IDs follow creation order. A queued check can lack a start time.
    [.[].check_runs[] |
      if (.id | type) != "number" or (.name | type) != "string" then error("invalid check") else . end |
      select(.conclusion != "skipped")] |
    group_by(.name) | map(max_by(.id)) |
    map({key: .name, value: {status, conclusion, at: (.completed_at // .started_at)}}) | from_entries'
