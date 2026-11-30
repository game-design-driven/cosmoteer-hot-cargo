# Plan: mission content in C# (spec 77)

Design decisions: spec/77-mission-content.md. Inventory: `uv run --no-project tools/missions-inventory.py`.

Steps (each one a PR, after the user answers the design questions):
1. Design PR (this one): spec 77 (reviewed by two agents, both reviews folded in), the inventory script.
2. Runtime: the content API (`HotCargo.Content`), the Roslyn compile and the symbol check (2634, 2635), the load check (2625), outcomes and pay (2611, 2612, 2621), triggers (2618), generic test commands and trace (2629, 2630), telemetry (2628), the co-op content hash (2637).
3. Proof: the proof mission end to end, with the old against new trace.
4. Batches: rolls (Shady trap, Stash); presence (Survey, FindLair, HoldPass, Sundive); delivery and roles (Tow x2, SalvageTow, Escort, Lead, MiningEscort); holds and waves (HoldOut, ClosePass); items and capture (HandOver, Prototype, Capture); missions made in code (Mayday, goods delivery, Buyer); offers (MechanicsArea chances).
5. CONTRIBUTING.md, skills and docs/content-guide.md (2639): new content only as C# content.

Coordination: the ship spawn block (spec 76, requirements 2600 to 2606) merged in #430.
