# Plan: Drop `spec/blocks.txt` and switch to per-file prefixed requirement IDs

## Decisions
- Use `S<section>-<number>` (e.g. `S77-1`, `S5-1`, no leading zeros) for all new requirements in `spec/<NN>-*.md`, written at line start as `- S77-1. ...` or `S77-1. ...`. Unambiguous vs numbers, dates, and hyphenated ranges (`spec 470-473`); zero collisions in the existing repo.
- Freeze the 1,161 existing plain numeric requirement IDs as an immutable compressed range tuple inside `tools/spec_refs.py`, so existing `src/` and `tests/` need zero churn while any newly added plain numeric ID (whether above 2709 or in an old gap) is rejected with a fix pointing to `S<sec>-<next>`. Works identically in shallow CI clones with no git history.
- Keep legacy single-file block ranges (like `spec 1770 to 1799`) valid without `spec/blocks.txt` when `first` is an existing legacy requirement, `first < last`, all defined requirements in `[first, last]` belong to the same file, and `last` is within 30 of the highest defined requirement in the range. Remove the obsolete `Requirements 1091 to 1099 stay free` line in `spec/45-autonomous-ships.md`.
- Delete `spec/blocks.txt` and `scripts/spec-block.sh`; keep `spec/renumbered.txt` for older branches that still cite pre-#296 numbers.

## Steps
- [ ] Update `tools/spec_refs.py` and `scripts/check-spec-numbers.sh` for per-file `S<sec>-<num>` IDs, frozen legacy IDs, and direct uniqueness/reference checks
- [ ] Delete `spec/blocks.txt` and `scripts/spec-block.sh`, remove obsolete free-range note in `spec/45-autonomous-ships.md`
- [ ] Add fast self-tests (`tools/test_spec_refs.py`) and wire them into CI `spec-numbers`
- [ ] Update `CLAUDE.md`, `SPEC.md`, `.claude/skills/hot-cargo-pr-flow/SKILL.md`, `.claude/skills/hot-cargo-coordinate/SKILL.md`, `docs/WORKFLOW.md`
- [ ] Verify locally (`scripts/check-spec-numbers.sh`, self-tests, `scripts/check-rules.sh`), delete `PLAN.md`, mark ready, check CI, queue
