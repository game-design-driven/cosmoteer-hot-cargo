# Mayday as content

Decisions:
- The Mayday roll and the victim spawn stay in C# (Missions/Mayday.cs). The start goes through a mission slot, `Slots.Mayday.Distress`, at the station that pays.
- A new typed step `Steps.Defend(ship, attackers)` replaces `MaydayObjective`.
- New blocks: the token `Hull(spawn)` and the mission effect `Remember(kind, ship)`.
- The tests use the generic `ms_*` commands.

Steps:
1. The Defend step, the Hull token and the Remember effect.
2. The Mayday content mission. Remove the objective, the metatype and the strings.
3. The tests on generic commands.
4. Specs 24 and 77, the content guide, the catalog docs.
5. PC tests: content-check, missions-mayday, coop-escort, affected tests, full suite.
