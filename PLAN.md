# Plan: mission fidelity gaps 13 and 14

Source: docs/mission-fidelity.md (PR #423), user decisions of 2026-11-29.

## Gap 13: a full hold drops the surplus loose
- `EventRunner.ChangeResource` gets the chooser. A gain that does not fit drops loose beside the chooser's ship (`SimQueries.DropLoose`). Line: `EventText.Loose`. No working ship: the "no storage" line stays.
- Spec: new requirement in 52-mission-items-and-hand-overs.md (block 2380-2389).
- Test: `events-outcomes`, full-hold step.

## Gap 14: Signal wrecks are real wrecks
- events.rules: `derelict_survey` and `hunter_wreck` keep their signal weight and need, lose the page, and name a hulk kind (`Wreck`).
- hulks.rules: kinds `survey_wreck` and `hunter_wreck` with a `Spawn` generator (spawns.rules). Vanilla abandoned ships never roll a kind with a Spawn.
- The Signal trigger spawns the wreck at the signal and stocks it with the kind (`Hulks.SpawnSignalWreck`).
- Hunter wreck: a dead combat ship and a junk pod beside it (the Black Box pattern). The pod holds the Hunter Recorder; 25 %: wired to a charge (Blast).
- New item `yarden_zamir.hunter_recorder`, action "Read the search pattern" (handler: heat −25 × HeatScale, tunable). Art: make_items.py.
- Spec: 46-world-actions.md (2353 onward), 22-events.md 69, 40 764, EVENTS.md, TUNABLES.md, docs/mission-fidelity.md.
- Tests: `events-abandoned` signal steps, `events-outcomes`, co-op step for the signal wreck and the item action.
