# Run end screen: score on every end, one screen, breakdown

## Decisions
- Overlay cause: vanilla `CareerGameModeManager.Update` opens its own `GameOverGui` when the crew is gone. `RunEndUi` opened a second one on the Hot Cargo loss, so two panels stacked.
- Fix: while the run is lost, the mod owns the vanilla `_gameOverGui` field: a prefix on `CareerGameModeManager.Update` replaces the vanilla screen once with the Hot Cargo one and keeps it up (vanilla removes it while crew lives).
- Loss score: the same `ScoreModel` formula. Lost units are gone, so only held units count (0 at a loss by requirement 9). Score is set by a Core hook in `Run.Win` and `Run.Lose`, before `RunEnded`.
- The end screen shows the run's record entry: WON/LOST, the score, its parts (`BreakdownText.Steps`), the Past Runs columns (`RunColumn`, `RecordRows.Cell`).

## Steps
1. Score on every run end (Core hook, Journey sets it, record keeps it for losses).
2. One game-over screen (Update prefix), win panel and loss screen share one body.
3. Specs 6, 49, 41, 75; UX.md, PLAYTEST.md.
4. Tests: unit, autotests (win, loss, one window), co-op step, screenshots.
