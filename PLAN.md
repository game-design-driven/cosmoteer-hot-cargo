# Ships that match their story

Branch feat/ship-fit. Stacked on #425 (feat/signal-wrecks) until it merges; then rebase on origin/main.

Decisions:
- A story ship that must hold an item gets one vanilla storage bay on its hull when it has none (Hulks.EnsureHold,
  StartingVault.PlaceOutside). Vanilla tag matching is any-of, so rules cannot ask for "combat with storage".
- Hunter Wreck: the dead hunter is the hulk; no recorder pod.
- The Black Box: the recorder is in the wreck; no capsule.

Steps:
1. [x] EnsureHold, hunter wreck, Black Box, tests (events-abandoned, chains-later, chains-recover-marker).
2. [ ] Rules-only fits from the audit (Refugee Convoy crew transports, Pirate's Honor text).
3. [ ] Specs and docs (2354, 1107, 2381, EVENTS.md, CHAINS.md, docs/mission-fidelity.md).
4. [ ] Screenshots, co-op step events.signal-wreck, PR.
