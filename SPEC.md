# Hot Cargo — game design spec and plan

Cosmoteer career mod. Target game version: 0.30.5a (assembly version 1.0.0, .NET 10).
Status: implemented in one batch. Tuning and playtests are open (section 18, step 8).

The sections are files in `spec/`, one per section, named `<number>-<name>.md` and read in number order. A new feature gets a new file with the next free section number. New requirements use the file's prefix `S<section>-<n>` with no leading zeros (for example `- S77-1. ...` in `spec/77-mission-content.md`); existing plain numeric IDs stay valid as frozen legacy IDs. Requirement IDs are unique across all files: find one with `grep -rnE '^(-\s+)?<id>\. ' spec/`. CI fails on duplicate section numbers or requirement IDs, mismatched file prefixes, newly added plain numbers, or missing references (`scripts/check-spec-numbers.sh`). Before you pick a new section number, check open PRs (`gh pr diff <number>`).
