# Plan: Claim Jumpers as a mining defense, map markers for every mission, safe leave early

Playtest 2026-11-30 (solo). Brief from the coordinator thread.

## Decisions
- Map marker cause: vanilla draws a mission on the system map only through a mission POI (`IsPOIAssociated`) or a ship on radar. `GetAreaLocation` only feeds the "closest objective" distance. Several Hot Cargo objectives return an area but own no POI, so they show nothing on the map.
- Fix: one shared target ring (`MissionMarkers`) for each mission in progress whose Hot Cargo objective has an area that no own POI covers. It follows the area. A new invariant fails when a Hot Cargo objective in progress shows nothing on the map.
- Claim Jumpers: the barge is the Ore Tender. It mines only while guarded. Goal: ore in its hold. Waves at ore shares. It completes when the goal is in and the live raiders are dead. Leave early pays the ore share.
- Leave early: the line opens the vanilla two-button dialog with the exact pay. Only its confirm button sends the MP input.

## Steps
1. Shared map marker, invariant, all-missions game test.
2. Leave early through a confirm dialog (Drone Siege, Claim Jumpers, Listening Post).
3. Claim Jumpers on the Ore Tender, ore goal, waves, pay by ore.
4. Barge fire fighting and defense (cause, numbers in tunables).
5. Specs and docs.
6. Tests: mining goal, fire, map marker, leave click, co-op step.
