# Plan: Replace `tools/determinism-allow.txt` with inline `// determinism: <reason>` comments

## Steps
1. Inspect all 88 currently allowed lines across `src/HotCargo/**` to confirm none is a real co-op determinism bug.
2. Add explicit inline `// determinism: <reason>` comments on every allowed line.
3. Delete `tools/determinism-allow.txt` and update `tools/determinism-lint.py` to require inline comments (plus a `--check-self` self-test).
4. Update `CLAUDE.md` line 72 to remove the reference to `tools/determinism-allow.txt`.
5. Run `dotnet build -c Release`, unit tests, `tools/determinism-lint.py`, `tools/determinism-lint.py --check-self`, `tools/area-deps.py`, and `scripts/check-rules.sh`.
6. Remove `PLAN.md`, mark PR ready, verify CI checks pass, and queue.

## Decisions
- Add inline `// determinism: <reason>` comments as trailing comments on `src/HotCargo/Core/TunablesFile.cs` and `src/HotCargo/Ux/UxArea.cs` (zero logic or line-number changes) rather than introducing file-wide exemptions in `tools/determinism-lint.py`.
