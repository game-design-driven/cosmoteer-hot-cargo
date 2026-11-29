# Mod ship designs in the vanilla ship database

Branch feat/mod-designs. Spec 76 (requirements 2600 to 2609).

Path: widen ShipBuilder. Code designs (ShipBuilder layouts) register in Core/ShipDesigns. After the game loads its rules
(Assets.ApplyPostLoadMods), each design is written to a ship file and added to the vanilla built-in ship database, once per
faction when it flies for a faction (faction paint, like the Ore Tender). Then every vanilla spawner, rules spawner and C# spawn
picks it by ID or tag, with the vanilla rules for allegiance, crew, stasis, tier and co-op.
Load check: every Ship/Ships ID and every ShipCriteria tag in the mod's .rules files must exist in the database.

Steps:
1. [ ] Core/ShipDesigns: registry, publish into the database, load check; patch on ApplyPostLoadMods.
2. [ ] Escape Pod and Odd Merchant layouts; EscapePod and OddMerchant spawns use them.
3. [ ] Tests: game test (spawn from content, load error), ShipCheck autotest covers the designs, co-op step.
4. [ ] Spec 76, EVENTS.md, MISSIONS.md, CHAINS.md, spec 2503 limit line.
5. [ ] Screenshots next to vanilla ships, PR, queue.
