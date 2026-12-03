# Plan: Generate catalog docs from typed C# definitions

## Decisions
- Use a lightweight stdlib Python generator (`tools/gen-catalog-docs.py`, ~0.7s, zero external dependencies, no dotnet build or game-refs needed) so `--check` drift verification can run in both CI `pr-text` (`scripts/check-rules.sh`) and CI `build` (`.github/workflows/check.yml`).
- Keep hand-authored design prose in each root doc and enclose every code-backed catalog table/graph in explicit `<!-- BEGIN GENERATED: <name> — tools/gen-catalog-docs.py (do not edit by hand) -->` .. `<!-- END GENERATED: <name> -->` blocks:
  - `TUNABLES.md`: timing summary table (`TunableTiming.cs`) + complete defaults reference for all 36 tunable sections (`*Hub.cs`, `*Tunables.cs`).
  - `TELEMETRY.md`: `Telemetry` tunables table (`TelemetryTunables.cs`). (The `## Events` table stays hand-authored because event payload shapes span helper methods and prose explanations.)
  - `MISSIONS.md`: complete mission catalog grouped by offer kind (`mod/content/**/*.cs`, resolving tunable chances and reward factors).
  - `WORLDS.md`: archetypes table (`WorldsTunables.SystemTypeWeights`, `mod/worlds/archetypes.rules`, `mod/worlds/strings.en.rules`) — also fixing the corrupted table row on line 14-15 — and world archetype missions table.
  - `CHAINS.md`: all 6 chains with generated Mermaid graphs (`mod/content/Chains/*.cs`) and the 10 stage missions table (`StageMissions.cs`).
  - `EVENTS.md`: all event pages grouped by trigger (`mod/content/Events/*.cs`).
- Delete `spec/16-default-tunables.md` (and remove its `TABLE_REL` special case in `tools/spec_refs.py`): it was an incomplete, stale hand-copied table of tunable defaults with zero citations anywhere else in the repo, and `TUNABLES.md` now generates every tunable default from code.

## Steps
- [ ] Build `tools/gen-catalog-docs.py` with `--check` drift mode and full parsing of `*Tunables.cs`, `TunableTiming.cs`, `mod/content/**/*.cs`, and `mod/worlds/`
- [ ] Add marker blocks to `TUNABLES.md`, `TELEMETRY.md`, `MISSIONS.md`, `WORLDS.md`, `CHAINS.md`, `EVENTS.md`, and run generator
- [ ] Delete `spec/16-default-tunables.md` and remove its `TABLE_REL` special case in `tools/spec_refs.py`
- [ ] Add self-tests (`tools/test_gen_catalog_docs.py`) and wire `--check` into `scripts/check-rules.sh` and `.github/workflows/check.yml`
- [ ] Update `CLAUDE.md` so agents run `python3 tools/gen-catalog-docs.py` instead of hand-editing catalog tables
- [ ] Verify locally (`gen-catalog-docs.py --check`, unit tests, `check-spec-numbers.sh`, `check-rules.sh`), delete `PLAN.md`, mark ready, check CI, and queue
