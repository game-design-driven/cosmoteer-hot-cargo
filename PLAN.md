# Plan: missions as data (spec 76)

Design decisions: spec/76-missions-as-data.md. Inventory: `uv run --no-project tools/missions-inventory.py`.

Steps (each one a PR, after the user answers the design questions):
1. Design draft PR (this one): spec 76, the inventory script. Wait for the user's answers.
2. Runtime: loader and load check (2625), Outcome results and Pay (2611, 2612, 2621), tunable paths (2623), triggers (2618), generic test commands and trace (2629, 2630), telemetry (2628).
3. Proof: the proof mission end to end, with the old against new trace.
4. Batches: rolls (Shady trap, Stash); presence (Survey, FindLair, HoldPass, Sundive); delivery and roles (Tow x2, SalvageTow, Escort, Lead, MiningEscort); holds and waves (HoldOut, ClosePass); items and capture (HandOver, Prototype, Capture); missions made in code (Mayday, goods delivery, Buyer); offers (MechanicsArea chances).
5. CONTRIBUTING.md and skills: new content only as data.

Coordination: no edits in mod/events, spawn code or ship designs until the "Ships that fit their story" PR merges.
