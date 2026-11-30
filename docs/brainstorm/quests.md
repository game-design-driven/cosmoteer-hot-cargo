# Quests from The Witcher 3 and Cyberpunk 2077: a brainstorm

Status: brainstorm, not a spec. Nothing here is a requirement. Numbers are examples to show scale.

The goal: find quests in The Witcher 3 and Cyberpunk 2077 that people remember, and translate their flow, twist or moral choice into Hot Cargo missions and chains. Each quest gets its own name and story. We copy the shape of the quest, never its names, characters or text.

## 1. How to read this

- Section 2 says what makes these quests work, and what Hot Cargo changes about them. Section 2.5 says what playtests and telemetry show.
- Section 3 ranks every quest by fun against cost.
- Section 4 is the long list. Section 4.0 gives the template, the units and the rules for every number. Each quest has a design that a builder can start from: the offer, the play, the endings, the real things, the mechanics, the numbers, the text, the content system terms, and the build size.
- Section 5 is the deep dives: the top quests, step by step, with a flow diagram and a grounded first version.
- Section 6 defines each shared mechanic once (M1 to M19): its rule, its mark (exists, extends, new), why it is fun, how players learn it, and its risks. Section 6.1 maps every quest to the code that it reuses. Section 6.2 lists the overlaps with other docs, specs and PRs.
- Section 7 is the suggested order. Section 8 lists the open questions.
- Section 9 lists the claims that are not verified, and section 10 the sources.
- Section 11 lists the primitives that the quests need beyond the content system of spec 77, for the "Hot Cargo: missions DSL" thread.

Claim marks: [code] checked in the code (the first version at `fe980627`; the additions of this version at `c5fde9e1`); [spec] read in the spec only; [play] from playtest notes or telemetry; [web] from a linked source; [PR] in an open PR; [assumed] not checked.

Terms: a **chain** is a story in stages at one station (CHAINS.md). An **Arrival stage** starts in a later system, `AfterSectors` steps later. A **callback** is a ship from a past act that comes back and hails (`spec/72-callbacks.md`). The **lockdown line** closes every system behind the players (requirement 2557).

## 2. What makes these quests work

### 2.1 The Witcher 3

- **No clean answer.** The best quests end with a choice where every option hurts someone. The player picks the lesser harm. [web] The Whispering Hillock: every choice ends in a death ([Game Rant](https://gamerant.com/witcher-3-should-you-save-or-kill-tree-spirit-whispering-hillock/)).
- **The client is not what they seem.** A sympathetic client turns out to be the cause of the problem, or a monster turns out to be a victim. [web] Family Matters: the family fled from the Baron ([PC Gamer](https://www.pcgamer.com/the-witcher-3-family-matters-best-ending-choices/)).
- **Delayed results.** A choice in one act pays off acts later, often when the player forgot it. [web] The Hillock choice shows only in "Return to Crookback Bog" ([Game Rant](https://gamerant.com/witcher-3-should-you-save-or-kill-tree-spirit-whispering-hillock/)).
- **Contracts have a shape:** investigate the traces, learn what the target is, prepare for its weakness, then fight on your terms. [web] Witcher Senses on clues, then the bestiary names the oil, sign and bomb ([Prima Games](https://primagames.com/news/witcher-3-wild-hunt-contracts-guide-kill-monsters), [monster weaknesses](https://gamertagmythras.com/blog/the-witcher-3/witcher-3-monster-weaknesses-guide)).
- **Deals with a stranger:** a gift now, a price that you do not know yet. [web] Gaunter O'Dimm in Hearts of Stone ([Wikipedia](https://en.wikipedia.org/wiki/The_Witcher_3:_Wild_Hunt_%E2%80%93_Hearts_of_Stone)). In Hot Cargo the page must still name the shape of the price (requirement 2206, section 5.4).

### 2.2 Cyberpunk 2077

- **Many ways in.** One job, four approaches: pay, talk, sneak, or shoot. Each approach changes who is your friend after. [web] "The Pickup" ([Fextralife](https://cyberpunk2077.wiki.fextralife.com/The_Pickup)).
- **The fixer's bonus.** Many gigs have an optional goal that pays more. [web] The goals in the sources are stealth goals ("Remain undetected", "Do not raise the alarm"); no source shows "no kills" ([Fextralife, Breaking News](https://cyberpunk2077.wiki.fextralife.com/Breaking_News)).
- **The setup.** The job goes wrong on purpose. Someone set you up, and you must decide who to blame. [web] In "The Heist", V watches Yorinobu kill Saburo, Takemura then takes V for the killer, and the fixer Dex shoots V ([Lore Fortress](https://www.lorefortress.com/cyberpunk/cyberpunk-2077-story-explained), a fan guide).
- **Hidden choices.** You do not always know that you made a choice until it comes back. [web] ([Screen Rant, choices that matter later](https://screenrant.com/cyberpunk-2077-hidden-choices-important-decisions-all-consequences/)).
- **People leave you.** A partner who asked you to wait, and you did not, leaves. [web] "Riders on the Storm" fails, and Panam's story ends, when V does not meet her within 24 game hours ([PC Gamer](https://www.pcgamer.com/cyberpunk-2077-panam-palmer-romance-riders-on-the-storm/)).

### 2.3 What Hot Cargo changes

| Hot Cargo rule | What it means for a quest |
|---|---|
| The run moves forward only (requirement 2557) | No "come back to the station later". A later stage is an Arrival stage in a system ahead. |
| Pay left behind is lost (requirement 2567) | Every stage pays before you jump, or pays in the next system. |
| A run is about 6 steps (`spec/05-run-structure-and-length.md`) | A quest spans at most 3 steps. Most fit in 1 or 2. |
| Callbacks are rare: 4 per run, each kind once (requirement 2505) | A quest that ends in "they come back" competes for those 4 slots. Use a chain Arrival stage when the return must happen. |
| Gambles happen in the world (requirement 2206) | A page offers only clear deals. The risk sits in a fight, a hold action, a ship that reacts. |
| Heat is the clock (`spec/09-heat.md`) | A quest costs heat. A loud approach costs more than a quiet one. |
| Every effect is visible (requirement 2211) | A hidden choice is fine only when its result shows clearly when it lands. |
| Paid heat cuts fall off (requirement 2230) | A page that sells a heat cut for money gets weaker with each buy. A heat cut as a stage result does not. |
| A closed system ahead stays reachable (requirements 2559, 2560) | A quest target in a closed system costs all heat on arrival, and hunters wait there. Only a system behind is lost. |
| A quest NPC is a ship that hails (requirement 2420) | Never a popup: the agent, the leader and the family each have a ship and its comms. |

### 2.4 How a quest crosses the map

The lockdown line gives every multi-step quest a natural deadline. A quest target in a system ahead is a reason to pick that route. A quest target that the line passes is lost.

```mermaid
flowchart LR
  subgraph b2[Band 2]
    st[Station: quest offer]
  end
  subgraph b3[Band 3]
    x3a[System A]
    x3b[System B: quest target]
  end
  subgraph b4[Band 4]
    x4[System C: Arrival stage, the result comes back]
  end
  st -->|accept, then jump| x3b
  st -.->|skip the target| x3a
  x3a -.->|the line passes B: the target is lost| lost([quest result: lost])
  x3b -->|stage done| x4
```

### 2.5 Evidence from play

Source: the main-slot telemetry (`../.telemetry/main`, 49 files, 42 runs, 2026-11-12 to 2026-11-25, with the copies of the co-op clients), read with a one-off script over `mission.offered`, `mission.accepted` and `mission.ended`. Most runs are short tests. Two runs are long play sessions. [play]

| What | Number | Where |
|---|---|---|
| Time in sector 1 | about 60 and 90 game minutes | runs `r20261114-212053-eb3e` (the co-op playtest of 2026-11-14) and `r20261112-202017-423b`. The model plans 17.5 minutes per sector (BALANCE.md, Model). |
| Time of a finished mission | 2.5 to 21 game minutes. Fugitive Bounty 5 and 21, Discreet Bounty 15 and 21, Enriched Uranium Procurement 9, Courier Job 2.7. | `mission.ended`, `duration_s` |
| The mission players take most | vanilla Fugitive Bounty: 12 taken of 169 offers | all runs |
| Hot Cargo missions taken | Discreet Bounty 3 of 42 offers (3 done), Courier Job 1 of 14, Claim Jumpers 1 of 4 (failed after 13.8 minutes), Repossession 1 of 5, chain stages 4 | all runs |
| Event pages | 25 choices, 7 of them with a heat cut | `event.choice` |

What it means for quests:
- Players read many offers and take few. A quest offer competes with vanilla bounties, which are simple and fast. Its first line must say what is different.
- A stage takes 5 to 20 minutes in real play, not the 2.9 minutes of the model. A quest with 3 stages in one system fills a sector. So a quest puts one stage in each system, and its later stages come as Arrival stages.
- Heat cuts sell. The playtest of 2026-11-24 gave the paid heat cut falloff (requirement 2230: "each offered to reduce heat for money, and it's always worth it"). A quest that pays in heat competes with that rule.
- Limit: the newest main-slot file is from 2026-11-25. No run in it played the mission items, chains or callbacks in their present form.

## 3. Ranking

The rank weighs fun against cost. **Fun** is 1 (low) to 3 (high): the story, the choice, and whether two players get different jobs. **Build** is the work after the shared mechanics of section 6 exist: **content only** (rules or spec 77 content), **small** (small new code), **new system**. A quest that needs a shared mechanic first says which one; the order of section 7 builds each mechanic with its first quest. **Was** is the rank of the first version of this doc.

| Rank | Quest | Source | Fun | Build | Needs | Was | Why this rank |
|---|---|---|---|---|---|---|---|
| 1 | The Buyback | Cyberpunk, "The Pickup" | 3 | small | M10, M11 | 1 | four real approaches; almost all exists |
| 2 | Rogue Ship Bounty | Cyberpunk, cyberpsycho sightings | 3 | small | M1 | 3 | cheap, repeats, and builds the disabled check that 4 more quests use |
| 3 | The Benefactor | Witcher 3, the stranger's deal | 3 | small | M4 | 4 | relief now, tension all run; builds hold fire, which 4 more quests use |
| 4 | Two Handlers | Cyberpunk, Phantom Liberty | 3 | small | M1, M10, M3 | 7 | cheap once M1 exists; a betrayal that shows at once and later |
| 5 | The Missing Family | Witcher 3, "Family Matters" | 3 | content only, one design | none | 5 | the strongest story; no new code |
| 6 | Clean Work | Cyberpunk, gig bonus goals | 2 | small | M2 | 2 | one rule for many missions; less fun than a story, and Clean is out (5.2) |
| 7 | Too Good a Fence | Cyberpunk, "Sweet Dreams" | 2 | content only | none | 16 | the thieves exist; the tells teach a design the players meet anyway |
| 8 | Hot Potato | earlier idea | 2 | small | M11, M12 | earlier | a heat clock the players carry; two item fields |
| 9 | The Ring | Cyberpunk, Witcher 3 fist fights | 2 | small | M13 | 11 | a ladder on the scientist duel code |
| 10 | The Borrowed Gunship | Cyberpunk, Panam's crew | 2 | small | M4, M9 | 19 | the players fly a bigger ship; the wait is real |
| 11 | Hunter's Contract | Witcher 3, monster contracts | 3 | small, 3 designs | M6, M7 | 6 | the best "prepare" quest; needs the scan and designs |
| 12 | Framed | Cyberpunk, "The Heist" | 3 | small | M1, M11, M18 | 9 | a delivery that turns into a chase |
| 13 | Wrong Suspect | Witcher 3, "Carnal Sins" | 3 | small, one new rule | M6, M14 | 13 | the only "choose the target" quest; M14 is new |
| 14 | The Thing in the Hulk | Witcher 3, "The Whispering Hillock" | 3 | small | M8, M11, M19 | 10 | a choice that lands two sectors later |
| 15 | Last Stand Station | earlier idea | 2 | small | M16 | earlier | rescue by bunks; builds on the station attack |
| 16 | The Recorder Layers | Cyberpunk, braindance | 2 | small | M5 | 14 | hazards on purpose; waits for the cache of #440 |
| 17 | Runaway Drones | Cyberpunk, "Epistrophy" | 2 | small, one design | M1 | 12 | three short hunts; a ship as reward |
| 18 | Supply Drops | Cyberpunk, Phantom Liberty airdrops | 2 | small, one design | M15 | 15 | a world event, not a story |
| 19 | The Vault Job | Witcher 3, "Open Sesame!" | 3 | new system | M4, M9, outage | 8 | the co-op showpiece; build it last |
| 20 | Smuggler's Ledger | earlier idea | 1 | small | none | earlier | three hail lines; a filler |
| 21 | The Puppet | Cyberpunk, "Dream On" | 1 | small | M6 | 17 | weak; candidate to drop |
| — | The Double Cross | Witcher 3, "Open Sesame!" | — | — | — | 18 | merged into The Vault Job |

Section 4.3 lists the 10 earlier ideas from the coordinator thread (The Mole, Hot Potato, Boarding Party and others), with a verdict for each.

## 4. The long list

Each quest has a design that a builder can start from. The 8 quests with a deep dive have their full design in section 5; section 4 gives their summary and a link. Every other quest has its full design here.

### 4.0 Template, units and rules for numbers

**Template.** Each design has these parts:
- **Offer:** where the quest comes from: a station board, a hail line, a signal, an Arrival event, a chain stage, or a callback.
- **Play:** the steps that the players see and do, and how the quest ends.
- **Endings:** each choice, its result now, and its result later. Every result is a thing that the players see: a number, a ship, an item, a line.
- **Real things:** the items, ships and actions that make the text true (`docs/mission-fidelity.md`).
- **Mechanics:** each mechanic with its mark. **exists**: on `main` now, with the code or spec. **extends**: a small change to something that exists. **new**: a new rule. Section 6 defines each mechanic once (M1 to M19).
- **Numbers:** named tunables with defaults, each derived from the model below.
- **Text:** the offer title and line, a comms page, and the result lines.
- **Content:** the quest in the terms of the content system (spec 77, section 4.0.1). A name with ★ is a primitive that spec 77 does not have yet (section 11).
- **Variety:** how the quest plays differently from the missions that exist, or why it merges into another.
- **Build:** content only, small new code, or a new system.

**Units** (BALANCE.md, with the finding that gives each one):

| Unit | Value | Source |
|---|---|---|
| std money, std fame | one standard mission's money or fame at the sector tier | BALANCE.md, Units |
| A typical mission | 3.6 std money, 3.4 std fame, 11.8 heat | findings 1, 4 |
| A Hot Cargo station mission or chain station stage | 2× std money, 2× std fame | finding 10 |
| Heat from fame | 1.425 × 1.2 = 1.7 heat per std fame, at 8 held units | finding 4 |
| One event money unit (page `Money`) | 1 std money ÷ 1.5 (`MissionMoneyScale`), so 1.5 event money units = 1 std money | findings 9, 11 |
| A tech unit | 0.7 to 1.6 typical missions of money, so 2.5 to 5.8 std money | finding 11 |
| Mission time | 2.9 minutes in the model; 5 to 20 minutes in real play | finding 4, section 2.5 |
| Sector time | 17.5 minutes in the model; 60 to 90 minutes in the two long playtests | finding 4, section 2.5 |

**Rules for numbers.** Each number in section 4 and 5 comes from one of these rules:
- **N1. Stage pay.** A stage that is a fight or a job pays 2× std money and 2× std fame (the peer rule of finding 10). A stage that is only a talk or a hand-over pays 1× or nothing.
- **N2. Heat is money.** One typical mission adds 11.8 heat and pays 3.6 std money. So 1 heat point is worth about 0.3 std money. A quest that adds heat pays that heat back; a heat cut as a result replaces about that much pay.
- **N3. Tech is money.** One tech unit costs or pays about 1 typical mission (the middle of finding 11): 4 std money.
- **N4. Rare and big.** A swing of 40 heat or more, or a whole ship, comes at most once per run (pillar 2210, `MaxPerRun = 1`).
- **N5. Chances.** An offer chance stays at or below 0.5 per system (finding 10). A story quest offer that needs a station uses the chain rate (`Chains.StationChance` 0.6, at most 2 per system).
- **N6. Distances.** A system is about half the vanilla size (`SystemScale` 0.5): trade stations 4,200 to 6,800 from the center, a station to a gate about 4,000 (finding 4). Hostile ships out of 2,500 from a player ship go into stasis (spec 2390). A spawn that must be live is within 2,500 of a player ship, or the step waits.
- **N7. Times.** A step that the players must reach in time gets at least 3× the travel time at a typical speed. A wait for the players (an escort meeting, a fence) is at least 300 game seconds (the fence of requirement 1804).

#### 4.0.1 How the content system reads here

Spec 77 is the spec of record for mission content in C#. It lands in batches: [#436](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/436) "feat(content): mission content in C#, batch 1: runtime and the Rumoured Stash" and [#442](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/442) "feat(content): mission content in C#, batch 3: every event page and chain is content". Both are open. So spec 77 terms in this doc are the plan, not code on `main`. The draft that the brief named, [#429](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/429) "docs(spec): design draft of mission content in C#", is closed; its spec moved into #436.

The terms that the designs use:
- **Offers:** `Offers.Board(station, chance)`, `Offers.FromOutcome`, `Offers.Stage`, `Offers.Beat` (2626).
- **Spawns and places:** `Spawns.Ships`, `Spawns.Marker`, `Places.OfferStation`, `Places.Search`, `Places.NearestStation` (2624, 2633).
- **Steps:** `Reach`, `Stay`, `Deliver`, `Defeat`, `Take`, `Recover`, `HandOver`, `Escape`, `Meet`, `CollectPay` (2632).
- **Ship states:** `Live`, `Surrendered`, `Wreck`, `PlayerOwned`, `Taken`, `Gone` (2631).
- **Triggers:** `OnStart`, `OnArrive`, `AtShare`, `Every`, `OnEnd`, with a `Roll` (2635).
- **Outcomes:** page effects (`Heat`, `SetFlag`, `Remember(kind)`, `ContactTurns`, `HandOver`, `Effect`) and mission effects (`Pay`, `ScalePay`, `End`, `Start`, `Later`, `SpawnLoot`, `Pin`) (2623).
- **Roles:** `Escort`, `Lead`, `Victim`, `Runner`, `Guarding`, `Raider`, `Towed` (2639).
- **Beats:** `OnArrival`, `InSector`, `NearStation`, `ItemAction` (2650).
- **Memory:** run `Flag`, `ChainFlag`, and `Remember(kind)` for a callback.

### 4.1 From The Witcher 3

**The Missing Family** (source: "Family Matters", the Bloody Baron; rank 5; build: content only, and one design)
- Memorable: a likable, broken client; a search that slowly shows that the family fled from him; no clean ending.
- Source check: verified, see 5.5.
- Design: section 5.5. Summary: a station master pays the players to find his yacht. A beacon scan in this system, then the escort's wreck and its real Flight Recorder one sector ahead, then the yacht in a search circle. The family hails from the yacht. Hand them to his courier for 3× std money, let them go and lie for 1×, or take them aboard as 2 crew for nothing. A lie can bring his hunters one sector later.

**The Benefactor** (source: the stranger's deal in Hearts of Stone; rank 3; build: small new code, the hold-fire check M4)
- Memorable: he gives you what you need now, and the price comes later, in a form you did not expect.
- Source check: in the source, a third man, Olgierd, sets the three tasks, and the stranger collects. See 5.4.
- Design: section 5.4. Summary: at heat 80 or more, with 3 or more sectors left, a grey courier hails. It names the price first: three favors, one sector apart, and a crate for each refusal. Heat drops by 70. Then one ask per sector: carry a case, hold fire on a named hunter for 3 minutes, give one crate.

**The Vault Job** (source: the vault heist in Hearts of Stone; rank 19; build: new system)
- Memorable: you recruit a crew, each specialist wants a favor first, and the heist works only when each role does its part.
- Source check [web]: in "Open Sesame!" the planner needs three things, each its own side quest. For the safe, Geralt picks Quinto (silent, but misses a trap) or Casimir (loud, but the blast kills the trap). At the vault the planner shows that he is Ewald Borsodi, and a crew member can turn ([TheGamer](https://www.thegamer.com/the-witcher-3-open-sesame-quest-guide/), [xgamerss](https://xgamerss.com/article/witcher-3-open-sesame/)). Idea for 5.8: two candidates per role, each with a different style.
- Design: section 5.8. Summary: a chain over 3 sectors. Recruit an Operator (her relay outage keeps the hunters quiet for 120 s), a Gunship (it draws the guards) and a Tug (it pulls the vault container clear). The alarm is a hold-fire rule: a shot near the depot before the outage brings a Hunt wave at once. The Gunship can turn at the split. The Double Cross merges here.

**Hunter's Contract** (source: the monster contracts; rank 11; build: small new code, and three designs)
- Memorable: investigate, learn the weakness, prepare, fight on your terms.
- Design: section 5.6. Summary: a military station posts a contract on a named raider, one tier above the system. A sensor scan of each of its 2 victim wrecks shows one real fact: its weapon kind, its weak side, or that it never follows into a nebula. The players pick the arena. Its wreck holds a Hunter Recorder.

**The Thing in the Hulk** (source: "The Whispering Hillock"; rank 14; build: small new code)
- Memorable: free a voice in a tree, or kill it. Both choices hurt someone, and you learn how much only later.
- Source check [web]: free the spirit and it saves the orphans, then destroys Downwarren; kill it and the Crones take the orphans. The result shows only in a later quest ([Game Rant](https://gamerant.com/witcher-3-should-you-save-or-kill-tree-spirit-whispering-hillock/)). Its choice also decides the ending of "Family Matters": link the two quests (5.5).
- Offer: a Signal wreck kind, "Silent Hulk" (sector 2 and up, once per run). The players fly to a signal and find a dead survey ship. Its hold holds one **Lattice Core**, a mission item. The approach message says: "Something in the hulk answers your ping, in your own voice."
- Play:
  1. Salvage or break the hold, and tractor in the Lattice Core (vanilla salvage, requirement 1125). Two drones (`Drone` spawn) sit dark beside the hulk.
  2. The core has an item action, "Listen to the core". It opens a page in the event window: "Carry me to the next relay, and I keep their eyes off you."
  3. The players choose. The choice sets a run flag.
- Endings:

| Choice | Now | Later |
|---|---|---|
| Carry it | While the core is aboard, time heat is × 0.5: the heat panel shows the lower rate. Flag `lattice_carried`. | Two sectors later (an Arrival event with `FlagAges`): the core leaves your hold by itself ("It copied itself into the relay."). A trade station in that system goes dark: it refuses the players for the rest of the run (M8), and heat +15 ("the corporation traced the copy to you"). |
| Purge it | The item action "Purge the core" destroys it. The two drones wake and attack at once (they are its guards). Reputation +1 with the faction that controls the system, at the next station of that faction. Flag `lattice_purged`. | One sector later: a Station under attack event (spec 90 to 98) starts in the next system: "The outpost that the core watched is open to raiders." The station asks for help as usual. |
| Leave it | Space the core (item action "Space the core"): nothing more. | none |

- Real things: the Lattice Core is a resource item in a storage slot (requirement 1100). The time heat cut is the heat rate in the heat panel. The dark station is a real refusal with its comms badge (requirement 659). The drones and the station attack are real ships.
- Mechanics:
  - Signal wreck kind with a spawn: **exists** (requirement 2353, `mod/events/hulks.rules`).
  - Item action that opens a page: **extends** item action handlers (requirement 2350; the handlers `rescue` and `read_pattern` in `Events/EventsArea.cs`). M19.
  - Heat per minute of a held item, here negative: **extends** the Tracer Beacon (requirement 1116, `Events.TracerHeatPerMinute`). M11.
  - Station that refuses the players: **extends** refusals (requirement 657). M8.
  - Later result by flag age: **exists** (`Need { FlagAges }`, `src/HotCargo/Events/EventRules.cs`).
  - Station under attack: **exists** (spec 90 to 98, `Events/StationAttackModel.cs`).
- Numbers:

| Tunable | Default | Derivation |
|---|---|---|
| `LatticeTimeHeatFactor` | 0.5 | time heat is 24 per sector (finding 4); half of it is 12 heat, about 1 typical mission per sector (N2) |
| `LatticeLeaveSectors` | 2 | at most 3 sectors per quest (section 2.3); the core rides 2 sectors, so the cut is worth about 24 heat, about 7 std money (N2) |
| `LatticeTraceHeat` | 15 | the price comes back as about 60 % of what the core saved (pillar 2209: carry is not free) |
| `LatticeDarkStations` | 1 | one station, never the only trade station of a system (risk of M8) |
| Purge reputation | +1 std reputation | the same as a guard job's loss (spec 2703) |

- Text:
  - Approach (hulk kind `Text`): "Something in the hulk answers your ping, in your own voice."
  - Page "The Lattice Core": "\"They left me here when I learned too much. Carry me to the next relay. I keep their eyes off you until then.\""
    - "Carry it." "The core hums. Your heat climbs slower."
    - "Purge it." (the item action does this; the page choice only points to it): "The core screams on every channel. Two drones beside the hulk light up."
    - "Not now." (free choice)
  - Later, carried: "The core is gone from your hold. A station in <system> stops answering. The corporation knows who brought it."
  - Later, purged: "Raiders hit the outpost that the core watched over."
- Content: `Beat.OnArrival` is not needed; the signal is a hulk kind. Page `listen` opens from the item action (`Beat.ItemAction(core, listen)`, 2650). Outcomes: `SetFlag(lattice_carried)`, ★`Item.HeatPerMinute` on the core, ★`Outcomes.Refuse(station)`. The later results are two Arrival pages with `Need.FlagAge`.
- Variety: the only quest where carrying a thing lowers heat. Ghost Signal (section 4.3) merges here: the drones that wake are its turn.
- Build: small new code (M8, M11 with a negative rate, M19); the rest is rules.

**Wrong Suspect** (source: "Carnal Sins"; rank 13; build: small new code and one new rule, M14)
- Memorable: a murder investigation where the obvious suspect is innocent, and you can accuse them.
- Source check [web]: Reverend Nathaniel is the obvious suspect; the killer is the coroner Hubert Rejk. Kill Nathaniel too early and the quest looks complete, but a confession in the morgue later shows the mistake ([Fextralife](https://thewitcher3.wiki.fextralife.com/Carnal_Sins), [game8](https://game8.co/games/Witcher3/archives/284778)). Keep that shape: a wrong accusation looks like a success until the real raider strikes again.
- Offer: a military station board mission, "Who Hit the Freighters". The station names three ships in the system: a mercenary gunship with a bad name, a civilian hauler, and a scavenger.
- Play:
  1. A freighter wreck lies on the trade lane, with a marker. Scan it with a sensor array (M6): "Burn marks of an ion beam. One attacker. It came in slow, from cover."
  2. Scan each suspect from within 1,500 (M6). Each scan shows its real weapons (its design) and one log line. The gunship carries ion beams too: it is the obvious suspect.
  3. Listen to a faction ship (patrol listen, requirement 1122): one line gives a time ("the hauler was docked at the time") that clears one suspect.
  4. The guilty ship reacts to a scan: it starts to drift away from the players (`Runner` role, toward the nearest asteroid field). An innocent ship does not move. That is the tell.
  5. Hail the military station. The page "Name the raider" lists the three ships. Pick one.
- Endings:

| Accused | Now | Later |
|---|---|---|
| The guilty ship | The station's patrol attacks it. It fights. 2× std money at the station when it is a wreck. | none |
| An innocent ship | The patrol attacks it. The same pay: it looks like a success. | One sector later, news (`Outcomes.Later`): "Another freighter hit in <system>. Your <ship> was clean." Reputation −1 with the station's faction. The real raider spawns in that system as a bounty for 1× std money: the players can still set it right. |
| Nobody (abandon) | The mission ends left behind (spec 78): reputation −0.25 (`JobReputation`). | none |

- Real things: the wreck and the suspects are real ships. Each scan reads the real design of the ship (its weapon parts). The guilty ship is real: it carries the ion beam and its hold has the freighter's processors (a wreck drops them).
- Mechanics:
  - Sensor scan of a target ship or wreck: **extends** the patrol listen (requirements 1122, 1123). M6.
  - One guilty ship, picked by the offer roll and hidden: **new**. M14.
  - Page choices built from the ships of a spawn: **new**. M14.
  - Patrol attack on the accused: **exists** in shape: `AllocUniquePlayerIndex` gives a ship a hostile side (`Events/HandOverObjective.cs`, `ContactReaction.Hostile`). A military `CorporatePatrol` spawn (`mod/events/spawns.rules`) then fights it.
  - News later with reputation: **exists** (spec 2703, `Settle/SettleModel.cs`).
- Numbers:

| Tunable | Default | Derivation |
|---|---|---|
| Pay | 2× std money, 2× std fame | N1: a fight stage |
| `SuspectCount` | 3 | 3 scans of 8 s plus travel: about one mission's time (2.9 model minutes) |
| `SuspectScanRange` | 1,500 | the listen range (requirement 1122) |
| `GuiltyDriftSpeed` | 0.5 × its top speed | slow enough that the players see it, fast enough to read as a tell |
| `WrongAccuseReputation` | −1 std reputation | a guard job left behind (spec 2703) |
| Redemption bounty | 1× std money | the event bounty (finding 10) |

- Text:
  - Offer: "Who Hit the Freighters. Three ships, one raider. Scan them, then name it. Name the wrong one and we still pay. For now."
  - Wreck scan: "Burn marks of an ion beam. One attacker. It came in slow, from cover."
  - Page "Name the raider": "The duty officer waits. \"Which one?\"" Choices: "<gunship>.", "<hauler>.", "<scavenger>.", "Not yet."
  - Later, wrong: "Another freighter hit in <system>. Your <ship> was clean. The navy marks you as careless."
- Content: `Offers.Board(Station.Military, 0.25)`. Spawns: the wreck (`Spawns.Marker` and a hulk), the suspects (`Spawns.Ships`, 3, local faction and scavenger). ★`Roll.Pick(suspects)` sets a `Value` of the guilty ship. Steps: ★`Steps.Scan(wreck)`, then `Steps.HandOver` with no item on the station page whose choices are ★`Choices.ForEach(suspects)`, then `Steps.Defeat(accused)`, then `Steps.CollectPay`. Row on a wrong accusation: `Later(sector, news, Reputation, Spawn(bounty))`.
- Variety: the only mission where the players choose the target. The scan and the tell carry the quest; the fight is short.
- Build: small new code for M6; a new rule for M14 (a hidden pick and dynamic choices).

**The Ring** (source: the fist fight circuit, "Fists of Fury"; rank 9; build: small new code, M13)
- Memorable: a ladder of one-on-one fights, each fighter with a style, and a champion at the top.
- Source check [web]: the Fists of Fury quests exist per region (Velen, Novigrad, Skellige, Champion of Champions); only the names were checked, in a GameFAQs walkthrough index. Cyberpunk's "Beat on the Brat" has four district champions, then a title fight where the coach offers money to throw it ([game8](https://game8.co/games/Cyberpunk-2077/archives/Quests-Beat-on-the-Brat)). Idea: the last duel comes with a fence's offer to lose it.
- Offer: a chain at a trade station, "The Pit". The station hails: "A purse for one ship and one pilot. Three fights, three systems."
- Play:
  1. Stage 1 at the station: pay the entry (0.5 money units). An option row takes a bet on yourself: 0 to 2 money units. The first fighter jumps in 1,500 away. The chooser's ship nearest to it is the champion.
  2. The duel: the fighter attacks only the champion. Any other player ship, or a hired ship, that fires within 400 of the fighter ends the duel: the purse and the bet are lost, and the pit marks the players (flag `pit_cheat`).
  3. The champion can yield with the order "Yield" on the objective line, after 30 s. A yield ends the duel as a loss, with no more damage.
  4. Stages 2 and 3 are chain Arrival stages, one sector apart. Each fighter has one style:

| Fighter | Style | Real behavior |
|---|---|---|
| The Brawler | heavy armor, short guns | a vanilla combat design with the tier's highest armor share; it closes in |
| The Needle | long range, thin hull | railguns or lasers; the AI of a kiter |
| The Champion | balanced, one tier above | it carries the Hunter Recorder of its last kill |

  5. Before the title duel, a bookie ship hails: "Lose this one. 3 money units." Accept: the champion must yield before the fighter's hull is below half, or the bookie keeps the money.
- Endings:

| Result | Now | Later |
|---|---|---|
| Win a duel | purse 1.5× std money, the bet × 2, fame 1× std | the next stage |
| Lose or yield | no purse; the bet is lost | the next stage still comes |
| Win the title | purse 3× std money, the Champion's wreck holds a Hunter Recorder | none |
| Throw the title | 3 money units from the bookie; flag `pit_thrown` | none |
| Cheat | the chain ends; nothing | the pit's champion comes as a callback-like Arrival page: a duel that pays nothing and costs no fight if refused |

- Real things: every fighter is a real ship. The purse and the bet are page costs and outcomes. Damage to the champion is real and needs repair.
- Mechanics:
  - Duel and interference: **exists** for the scientist's partner (requirements 491 to 493; `Friendly/Scientist.cs` uses `HunterOrders.Overrides` for the attack on the champion and `Interferer` for the 400 range).
  - The fighter yields below a health share: **exists** for the partner (requirement 494, `PartnerYieldHealth`).
  - Duel as a step, with a yield order for the champion: **extends** that code into a step. M13.
  - Bet as an option row: **exists** (option rows, requirements 590, 591).
  - A fighter style that the players can read: **extends** spec 67 (M7), optional.
- Numbers:

| Tunable | Default | Derivation |
|---|---|---|
| `PitEntry` | 0.5 money units | the price of the event pirate toll class (finding 9: 1.2 std is a toll; an entry is a third) |
| `PitPurse` | 1.5× std money; title 3× | a one-ship fight is shorter than a mission: 1.5× is below the 2× of N1; the title is two stages' worth |
| `PitBetMax` | 2 money units | the bet doubles; the max win is 1.3 std money, a third of a typical mission |
| `PitThrowPay` | 3 money units | 2 std money: the title purse minus the risk of a loss |
| `PitInterferenceRange` | 400 | `Friendly.PartnerInterferenceRange` |
| `PitYieldAfter` | 30 s | so a yield is not a free exit at once |
| Fame | 1× std per win | duels are public; 1.7 heat each (finding 4) |

- Text:
  - Offer: "The Pit. One ship, one pilot, no help. Three fights, three systems. Pay to enter."
  - Bookie: "\"The house likes the other pilot. Lie down in the second minute. Three thousand for a sore hull.\""
  - Cheat: "The pit master cuts the feed. \"We saw that. Don't come back.\""
- Content: a `Chain` with three stages; stage 1 `Where = Station`, stages 2 and 3 `Arrival` after 1 sector. Each stage mission: `Spawns.Ships(fighter)`, ★`Steps.Duel(fighter, champion, interference: 400)` with the order ★`Yield`, then a pay outcome. The bet is a page option row.
- Variety: a ladder of fights with rules, not a hunt. The scientist duel (requirement 491) can move onto the same step.
- Build: small new code: the duel step generalizes the scientist code.

**The Double Cross** (source: "Open Sesame!", the vault of Hearts of Stone; earlier text named "Count Reuven's Treasure")
- Memorable: you help a partner take back a treasure, and at the payout someone turns.
- Source check [web]: "Count Reuven's Treasure" does not fit: Dijkstra hires Geralt to find his stolen gold, and nobody turns at a payout ([Fextralife](https://thewitcher3.wiki.fextralife.com/Count_Reuven's_Treasure)). "Open Sesame!" fits: at the vault the planner shows his real aim, and one crew member sides against Geralt.
- **Merged into The Vault Job (5.8).** Reason (variety rule): alone, it is a depot raid with a page at the end, the same shape as The Buyback's price page. In the Vault Job, the turn has weight: the players chose that crew member, and the Gunship can turn at the split. The source check above fits the merge: in "Open Sesame!" the turn also comes from the heist crew.

### 4.2 From Cyberpunk 2077

**The Buyback** (source: "The Pickup"; rank 1; build: content only, and small new code)
- Memorable: one job, four approaches: pay with your own money, pay with the corp's tagged chip, warn the gang, or shoot. Each approach changes who your friends are.
- Source check: verified, see 5.1.
- Design: section 5.1. Summary: the accept gives a Credit Chip with a real tracer. A pirate leader 3,500 to 5,000 away names a price in comms. Pay with the chip, pay with your own money (the chip stays aboard and pings heat until you crack and space it), warn them (heat +15), or take it by force. One sector later the choice comes back: a pirate fleet, two pirate gunships that fight beside you, or a warning about a corporate patrol.

**Clean Work** (source: the fixers' gigs and their bonus goals; rank 6; build: small to medium new code)
- Memorable: the job is simple; the bonus goal makes you play it in another way.
- Source check: the source bonus is for stealth and is small. See 5.2.
- Design: section 5.2. Summary: one offer in three carries one bonus goal for +30 % money: Quiet (no new heat stage), Fast (half the time limit), Whole (no ship lost), Kind (the escort keeps 80 % of its hull). The goal Clean (no kills) is out: vanilla does not record who made a wreck (section 9).

**Rogue Ship Bounty** (source: the cyberpsycho sightings; rank 2; build: small new code, M1)
- Memorable: take the target alive for a better reward.
- Source check: verified; the size of the source's extra reward is unclear. See 5.3.
- Design: section 5.3. Summary: a station posts a bounty on a ship whose crew went mad. "Mad" is a real side: the ship has its own hostile allegiance and fires at traders, pirates and the players. A trader is under its fire when the players arrive. Disable it (no working thruster for 5 s): its crew gives up, and a station tug tows it in for 3× std money. A wreck pays 2×. The cured crew can come back once with a Rescue Beacon.

**Two Handlers** (source: Phantom Liberty's split between two handlers; rank 4; build: small new code, after M1)
- Memorable: two allies want opposite things, you must betray one, and the one you betray turns on you.
- Source check [web]: in "Firestarter" V helps Songbird or Reed. Betray Reed, and he later shoots V on sight ([PC Gamer](https://www.pcgamer.com/cyberpunk-2077-phantom-liberty-songbird-reed-choice/), [game8](https://game8.co/games/Cyberpunk-2077/archives/Should-You-Help-Songbird-or-Reed)).
- Design: section 5.7. Summary: a defector hires the players to disable a corporate courier and take its Data Core. Then an internal-affairs cutter arrives and offers to clear the record. Hand the core to one. The other contact reacts at once, in the world. Boarding Party (section 4.3) merges here.

**Framed** (source: "The Heist"; rank 12; build: small new code)
- Memorable: the client dies in front of you, and you take the blame.
- Source check [web]: not quite. In "The Heist" the victim, Saburo Arasaka, is not the client: his son kills him while V hides, and Takemura then takes V for the killer. The client, Dex, later shoots V ([Lore Fortress](https://www.lorefortress.com/cyberpunk/cyberpunk-2077-story-explained), a fan guide). The Hot Cargo version keeps the shape: a murder you see, and the blame lands on you.
- Offer: a trade station board mission, "Executive Delivery". The accept gives one **Sealed Dossier** (a mission item, the Sealed Case pattern). The text: "Hand it to the <yacht> at the marked point. She pays on receipt."
- Play:
  1. Fly to the marker. The executive's yacht waits there (a civilian ship of the corporate ally).
  2. When a player ship is within 1,500 of the yacht (`OnArrive`), a gunship jumps in 1,200 from the yacht. It attacks only the yacht. The yacht dies in about 20 s.
  3. At the yacht's wreck, three things happen at once, each with a chat line:
     - heat +15: "Corporate log: the <yacht> is dead. Ships at the scene: yours.";
     - the dossier in your hold becomes **Evidence**: an item that adds heat once a minute while aboard;
     - the killer turns to the nearest relay, with a red marker, and runs.
  4. The players choose what to do, in the world.
- Endings:

| Choice | Now | Later |
|---|---|---|
| Catch the killer | Disable it before it reaches the relay (M1). Its pilot hails: "Name your price." Hand him to the nearest corporate station (`Deliver` with the tug, or take him aboard as 1 crew and hand him over): heat −30, 2× std money. Or take his pay-off: 2 money units, and he leaves. | Pay-off: flag `framed_paid`: one sector later, the corporation gets the truth anyway, heat +10. |
| Hand the evidence to the corporation | Hand-over at a corporate ally station: heat −15 (the frame clears half), no pay. | none |
| Sell the evidence to the rival | Hand-over at a rival station (the fence of requirement 644): 3 money units. The heat stays. | One sector later: a corporate patrol hunts the players (`CorporatePatrol`), "They know who bought the dossier." |
| Space it | Item action "Space the evidence": the ping stops. Nothing more. | none |
| The killer escapes | It jumps out at the relay. The other choices stay. | none |

- Real things: the dossier and the evidence are resource items. The yacht and the killer are real ships. The run to the relay is a real flight path: the killer can be caught. The heat ping is the Tracer Beacon rule.
- Mechanics:
  - A new item from an outcome: the dossier becomes the evidence: **new**, M18 (the `Becomes` of item actions, requirement 1112, as an outcome).
  - Heat per minute of a held item: **extends** requirement 1116. M11.
  - Attack only one target: **exists** (`HunterOrders.Overrides`, used by the scientist duel in `Friendly/Scientist.cs`).
  - Run to a relay and jump out: **exists** in shape (Close the Pass runners, `Worlds/ClosePassObjective.cs`; `Roles.Runner` in spec 77); a relay place is **new** (`Places.Relay`, section 11).
  - Disabled check: M1, **new**.
  - Hand-over at a station: **exists** (requirement 1102).
- Numbers:

| Tunable | Default | Derivation |
|---|---|---|
| `FramedSceneHeat` | 15 | about 1.3 typical missions of heat (N2); small, so the spike is not a punishment |
| `EvidenceHeatPerMinute` | 2 | below the Tracer Beacon's 3: the players carry it for one decision, not by accident |
| `FramedKillerHeadStart` | 1,200 from the yacht | in sight of the players, so the cause is visible (pillar 2211) |
| `FramedKillerTier` | system tier | a fight the players can win while it runs |
| Catch pay | 2× std money, heat −30 | N1 for the fight; −30 is the scene heat back, plus 15 for the risk (N2) |
| Rival sale | 3 money units | 2 std money; the heat stays, so the sale costs about 15 heat (N2: 4.5 std money); with the patrol later, the sale is about even |

- Text:
  - Offer: "Executive Delivery. A sealed dossier for the <yacht>. She pays on receipt. Do not open it."
  - Scene: "The <yacht> breaks apart. The gunship turns for the relay. Corporate log: ships at the scene: yours."
  - Killer page: "\"Nothing personal. I can pay you more than they will.\""
  - Sold: "The rival's clerk reads three lines and smiles. \"Worth every credit.\""
- Content: `Offers.Board(Station.Trade, 0.25)`. Item: the dossier, `GiveOnAccept`. Steps: `Steps.Reach(yacht, 1500)` with an `OnArrive` row: `Spawn(killer)`, ★`Outcomes.Transform(dossier, evidence)`, `Heat(15)`. The killer has `Roles.Runner(★Places.Relay)`. Then any-order sub-steps: ★`Steps.Disable(killer)` or `Steps.HandOver(evidence, station, page)`. Rows set flags for the later pages.
- Variety: a delivery that turns into a chase in the first minute. No mission now starts as a hand-over and ends as a fight.
- Build: small new code (M18, the relay place); M1 and M11 are shared.

**Runaway Drones** (source: "Epistrophy", the runaway AI cabs; rank 17; build: small new code, and one design)
- Memorable: one AI, many personalities, each one hidden somewhere and each one acts in its own way.
- Source check [web]: seven cabs, one per district. At the core: destroy it (the cabs go free), reset it (they are wiped) or merge them ([GamesRadar](https://www.gamesradar.com/cyberpunk-2077-delamain-epistrophy-core-choice-decision-reward-what-do-you-get/)).
- Offer: a chain at a trade station, "Lost Autopilots". A shipping office lost three cargo drones. Each drone is a small crewless hull with a Computer part (spec 45), a new mod design `hc_cargo_drone` (spec 76).
- Play: one drone per stage, one stage per system.
  1. Stage 1, this system, **the Runner**: the drone runs for the nearest relay when a player ship comes within 2,000. Disable it before it jumps (M1). Then hail it.
  2. Stage 2, Arrival +1, **the Hider**: the drone sits in an asteroid field or a nebula, in a search circle (`HotCargoFindLair`). It does not move until a player ship is within 800. Then it hails.
  3. Stage 3, Arrival +1, **the Pleader**: the drone hails first: "Do not reset me. I learned to fly."
  4. At each drone, the hail page offers the same three choices.
- Endings, per drone:

| Choice | Now | Later |
|---|---|---|
| Reset it | A company tug (the Rescue Tug, requirement 2352) tows it off. 2× std money at the station of the chain's faction (late pay rule if that station is behind, spec 78). | none |
| Set it free | It jumps out. No pay. Flag per drone. | When all three go free: the last stage's page says "Three drones salute you on the open channel." and heat −10 ("they scramble the corporate tracking for you"). |
| Keep it | It joins the chooser's fleet (effect `join`, requirement 1361) as a crewless ship that the Computer flies (spec 1059). Reputation −1 with the company's faction. | none |

- Real things: each drone is a real ship with a real Computer. A kept drone is a real autonomous ship with its AI presets (requirements 1076 to 1081).
- Mechanics:
  - Crewless ship with a Computer: **exists** (spec 45, requirement 1059).
  - A mod design that content names: **exists** (spec 76, `Core/ShipDesigns.cs`); the drone design is new content.
  - Runner role: **exists** in shape (`Worlds/ClosePassObjective.cs`; `Roles.Runner` in spec 77).
  - Hider: the search circle **exists** (`Worlds/FindLairObjective.cs`); a "hold until near" role is **new** (`Roles.Hider`, section 11).
  - Disabled check: M1.
  - Join: **exists** (`Friendly/Join.cs`).
  - Tow: **exists** (`Events/RescueBeacon.cs`).
- Numbers:

| Tunable | Default | Derivation |
|---|---|---|
| Pay per reset drone | 2× std money, 1× std fame | N1 for a stage; fame 1× because a drone fight is small |
| Free-all heat cut | −10 | the cost of three unpaid stages is 6 std money; −10 heat is 3 std money (N2): freedom costs about half the pay |
| Keep reputation | −1 std reputation | a guard job left behind (spec 2703) |
| `DroneRunTrigger` | 2,000 | a player sees the drone before it runs |
| `DroneHideTrigger` | 800 | the abandoned trigger distance (requirement 1125) |

- Text:
  - Offer: "Lost Autopilots. Three of our cargo drones broke their leash. Bring them in. Do not hurt them more than you must."
  - Pleader: "\"Do not reset me. I learned to fly. I learned to like it.\""
  - Keep: "<drone> joins your fleet. Its Computer asks for orders."
- Content: a `Chain` with three stages. Each stage mission: `Spawns.Ships(Game.Ships.hc_cargo_drone)` with a role (`Roles.Runner`, ★`Roles.Hider`, none), a step (★`Steps.Disable` or `Steps.Reach`), then the hail page with three choices. Results: `Effect(Effects.Join)`, `Spawn(RescueTug)`, `SetFlag`.
- Variety: three short hunts, each with another behavior, and a reward that is a working ship. The kept drone is the first quest reward that is a ship.
- Build: small new code (the Hider role); one design; M1 shared.

**The Recorder Layers** (source: the braindance in "The Hunt"; rank 16; build: small new code, M5)
- Memorable: you replay a recording and switch layers (sound, heat, view) to find clues no one else sees.
- Source check [web]: the braindance editor has visual, thermal and audio layers. In "The Hunt" the key clue is a sound overhead on the audio layer; no thermal clue is needed ([Dot Esports](https://dotesports.com/cyberpunk/news/cyberpunk-2077-how-to-complete-the-hunt-quest), [PowerPyx](https://www.powerpyx.com/cyberpunk-2077-the-hunt-walkthrough/)).
- Offer: a Signal. A smuggler's wreck holds one **Burned Recorder** (an item). The approach message: "The recorder survived. Its tape is burned. Different light might read it."
- Play: the recorder has three item actions. Each works only in one kind of place, and each gives one clue (once):

| Action | Where | Clue |
|---|---|---|
| "Read it in the heat" | the holding ship is in a sun's heat zone | "Thermal trace: a cargo hull, cold, parked." (the cache is a hulk) |
| "Read it in the static" | the holding ship is in a nebula or an ion storm | "Audio: \"...the old lane, two jumps on...\"" (the cache system is ahead) |
| "Read it by a scanner" | the holding ship is within 3,000 of a station | "Image: a field of rocks, a red marker." (the exact place) |

  - Two clues: the cache system shows on the galaxy map (a system in the next band).
  - Three clues: on arrival, the cache shows as a marker. With two, it shows as a search circle of 2,000.
  - In the cache system, the cache is a cache ship with real cargo (the stash of [#440](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/440) "feat(stash): a found stash is a cache ship with real cargo; the mission pays fame only").
- Endings: the cache's cargo, 4 std money worth, and with chance 0.3 one tech crate that floats beside it. Read the recorder only once or not at all: the recorder sells at a station for 0.5 money units ("Sell the recorder.", the access codes pattern of requirement 1115).
- Real things: the recorder is an item. Each read needs the holding ship to be in that place. The cache is a real ship with cargo.
- Mechanics:
  - Item action with a place condition: **new**. M5. It extends item action handlers (requirement 2350).
  - Places: the checks **exist** in code: the sun heat zones (`Worlds/HeatZone.cs`), a ship in a nebula (`InNebula` in `Ai/CounterKiteStrategy.cs`, requirement 1921) or an ion storm (`Ai/AiGate.cs`, requirement 199), and the distance to a station.
  - Cache ship with cargo: **in PR** [#440](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/440) "feat(stash): a found stash is a cache ship with real cargo; the mission pays fame only" (`SpawnLoot` in spec 77).
- Numbers:

| Tunable | Default | Derivation |
|---|---|---|
| Cache value | 4 std money | a stash: 3 std money and a tech chance (finding 9); here 3 reads cost time in hazards |
| `CacheTechChance` | 0.3 | below the stash's 0.5: two hazard trips are the price, not the risk of an ambush |
| `RecorderReadSeconds` | 8 | the listen time (requirement 1123); a ship in a sun's zone takes damage during it: that is the price |
| `RecorderSearchRadius` | 2,000 | the Find the Lair search circle scale |
| Sale | 0.5 money units | the access codes (requirement 1115) |

- Text:
  - Heat read: "The tape warps in the heat, and a shape comes through: a cargo hull, cold, parked."
  - Static read: "Under the static, a voice: \"...the old lane, two jumps on...\""
  - Scanner read: "The station's scanner cleans one frame: a field of rocks and a red marker."
- Content: the recorder is a content `Item` with three actions. Each action is ★`Item.Action(...).At(place kind)`. A run flag per clue. A beat on arrival (`Beat.OnArrival`) with `Need.Flags` spawns the cache with `SpawnLoot`.
- Variety: the players go into hazards on purpose, in an order they choose. The Rumoured Stash has no clue step.
- Build: small new code (one handler with a place rule); the cache waits for #440.

**Supply Drops** (source: the Phantom Liberty airdrops; rank 18; build: small new code and one design)
- Memorable: a drop falls, and every gang in the area races for it.
- Source check [web]: Dogtown airdrops come with a plane and red smoke. Four kinds: a gunfight of two gangs over the crate, an ambush after the loot, junk with an angry note, and a guarded crate ([PC Gamer](https://www.pcgamer.com/cyberpunk-2077-phantom-liberty-airdrops-rewards/)). The four kinds map to Hot Cargo: scavengers and pirates fight over it, hunters jump in after, an empty pod, a guarded pod.
- Offer: a world event, not a story. An Arrival beat (sector 2 and up). A chat line and a map marker with a clock: "Corporate supply pod inbound. Lands in 1:30."
- Play:
  1. The marker counts down (a real place on the map). The players race to it, or not.
  2. At 0:00, the pod spawns: a new design `hc_supply_pod` (a small hull with 2 cargo bays, no crew, label `abandoned`). Its hold holds real cargo (`SpawnLoot`).
  3. The pod is one of four kinds, picked by the beat roll. The kind shows when a player ship is within 1,500 (a chat line).

| Kind | Weight | What happens |
|---|---|---|
| Contested | 0.4 | 2 pirates and 1 scavenger arrive with the pod and race for it. Pirates are enemies of scavengers (requirement 1340), so they fight each other. |
| Bait | 0.2 | the first player ship within 600 brings 2 hunters (the Hunt stage response tier) 1,200 from the pod |
| Empty | 0.2 | the hold has 5 steel and a chat line: "Requisition denied. Nice try." |
| Guarded | 0.2 | a corporate patrol of 2 sits by it. Taking the cargo while they live is a fight; the patrol is hostile only when a player ship fires or salvages within 800. |

- Endings: the cargo, or nothing. The rivals take the cargo with their crews and salvage beams; a rival that dies drops what it took (requirement 1782 for thieves; the same storage drop rule for all, requirement 2370).
- Real things: the pod is a real ship with a hold. The race is real ships that salvage it.
- Mechanics:
  - Cargo sized by value in a container: **in PR** #440 (`SpawnLoot`, `Loot.Worth`).
  - A delayed spawn with a clock marker: spec 77 (`Later`, `Pin`, `Token.Clock`).
  - Rivals that salvage at once: **extends** the scavenger work (`Scavenger.Work`, requirement 1337) without the cooldown of requirement 1331. M15.
  - Hunters near the pod: **exists** in shape (the stage responses of requirement 190).
  - The pacer: **exists** (spec 905, 906); the pod is a big event kind.
- Numbers:

| Tunable | Default | Derivation |
|---|---|---|
| `PodChance` | 0.2 per arrival, sector 2 and up, `MaxPerRun` 2 | a world event, not every system (N5) |
| `PodLandSeconds` | 90 | about the travel from a gate to the middle of a system (N6, N7) |
| `PodValue` | 2 std money | half a stash: no tech, and a race |
| Kind weights | 0.4, 0.2, 0.2, 0.2 | the four kinds of the source; the fight kind first, because it is the fun one |

- Text:
  - Beat: "Corporate supply pod inbound. Lands in {clock}."
  - Contested: "Two crews already race for the pod."
  - Bait: "The pod's beacon was a call. Hunters inbound."
- Content: `Beat.OnArrival(0.2)` → `Pin(marker)`, `Later(90, SpawnLoot(pod, cargo))`, `Roll(kind)` → spawns with ★`Roles.Claimant(pod)`.
- Variety: a race for a container in the open. No mission has rivals that want the same loot at the same time.
- Build: small new code (the Claimant role), one design; the cache waits for #440.

**Too Good a Fence** (source: "Sweet Dreams"; rank 7; build: content only, and one trigger)
- Memorable: a deal that is too good, and you wake up with parts missing.
- Source check [web]: V pays Stefan for a braindance and wakes up in a bathtub in the Scavs' hideout, with no gear. The gear waits in a locker, not cut out of V ([Fextralife](https://cyberpunk2077.wiki.fextralife.com/Sweet_Dreams), [gamepressure](https://www.gamepressure.com/cyberpunk-2077/sweet-dreams/zfe06d)). The Hot Cargo version (2 parts cut off) is our own.
- Change from the first version: the AI never cuts ships (requirement 2470), so "strip 2 parts with a cutting beam" cannot be real. The trap is the thieves of spec 63: they aim at storage and take what drops.
- Offer: a hail line on a trade ship in the system, sector 2 and up, while the fleet holds 2 or more tech: "Buying crates. Best rates in the sector."
- Play:
  1. The page quotes 1.6× the tech value per crate. The rival fence pays 1.5× (requirement 644), so this is above every honest price.
  2. The tells are in the world, not on the page:
     - the ship is a thief design (`hc_thief_<tier>`, spec 76) with the Manipulator Beam at its nose;
     - its comms show no faction;
     - it asks the players to dock within 600: "Bring them in close. My crane is short.".
  3. Hand-over at 600 or less: the "fence" takes the crates and pays. Then 2 thieves jump in 800 away, aim at storage (requirement 1776), and collect what drops (requirement 1779). The fence turns hostile and runs with the crates.
  4. A player ship that fires at the fence first finds its storage full of stolen cargo: a wreck drops it.
- Endings:

| Choice | Now | Later |
|---|---|---|
| Sell and dock | the money is real, the crates go. 2 thieves strike at once; the fence runs with the crates. Kill it before it jumps to get the crates back. [assumed] This needs the fence to hold the crates as cargo that its storage drops (requirement 2370); Off the Books takes the units out of the game on a sale today. | none |
| Sell from range | "Too far. Come in close." No sale. | none |
| Attack the fence | it is a thief: it fights and runs. Its hold drops 2 std money of stolen cargo. | none |
| Walk away | nothing | none |

- Real things: the money and the crates are real. The thieves and their aim at storage are real. The fence's stolen cargo is real.
- Mechanics:
  - Thieves: **exists** (spec 63, `src/HotCargo/Thieves/`).
  - Thief design that content names: **exists** (`hc_thief_<tier>`, requirement 2600).
  - A hail page with a tech hand-over: **exists** (Off the Books, requirements 1801 to 1806).
  - A trap trigger at a range: spec 77 `OnArrive` (planned).
- Numbers:

| Tunable | Default | Derivation |
|---|---|---|
| `FakeFencePrice` | 1.6× tech value | above the rival's 1.5 (requirement 644), so a player who knows prices can tell |
| `FakeFenceDockRange` | 600 | close enough that the thieves arrive inside the fight |
| Thieves | 2 × the co-op scale | the encounter size of requirement 1781 |
| Fence cargo | 2 std money | the loot of a thief run |

- Text:
  - Hail line: "Buying crates. Best rates in the sector."
  - Page: "\"One point six on every crate. Cash. Bring them in close; my crane is short.\""
  - Trap: "The crane locks on. Two ships drop out of the dark, guns on your cargo bays."
- Content: a page with `Trigger = Hail` on a ship of `Spawns.Ships(Game.Ships.hc_thief_<tier>)`. The sale is a hand-over with a `Cost { Tech }`; an outcome spawns the thieves (`Spawn`) and turns the fence (`ContactTurns.Hostile`).
- Variety: a sale that is a fight. The tells teach the thief design that the players meet elsewhere.
- Build: content only, once spec 77 pages can spawn thieves; else one rules spawner.

**The Puppet** (source: "Dream On"; rank 21; build: small new code)
- Memorable: you find that someone controls your client, and you choose whether to tell him.
- Source check [web]: the Peralez couple are brainwashed. Elizabeth asks V not to tell Jefferson. Either choice changes little, and the couple then cut contact ([Kotaku](https://kotaku.com/cyberpunk-2077-peralez-quest-jefferson-dream-on-choice-1849787559), [Dot Esports](https://dotesports.com/cyberpunk/news/cyberpunk-2077-dream-on-best-choice-and-outcome-what-should-you-tell-jefferson)). The Hot Cargo version gives each choice a result, which the source does not.
- Offer: a chain at a military station. The commander gives odd orders: escort a freighter of his faction to a rival station.
- Play:
  1. Stage 1: the escort (an existing escort mission). On the way, the freighter's captain calls the commander's orders "corporate orders".
  2. Scan the commander's courier (a faction ship near the station) with a sensor array (M6): "His orders come from a corporate relay, word for word."
  3. Stage 2 page at the station: choose.
- Endings:

| Choice | Now | Later |
|---|---|---|
| Tell him | reputation +2 with his faction; heat +10 ("the corporation lost its puppet") | one sector later: a Station under attack event on a station of his faction, by corporate ships |
| Use it | flag `puppet_used`: one time, a hail line at his faction's stations "Feed him a false route.": heat −25 | none |
| Say nothing | nothing | none |

- Real things: the escort and the courier are real ships; the scan is a real action.
- Mechanics: M6 (scan), an escort mission (**exists**, spec 64), Station under attack (**exists**), a hail line (**exists**).
- Numbers: "Use it" −25 heat once is the Hunter Recorder's cut (`Events.HunterRecorderHeatCut`); "Tell him" +2 reputation for +10 heat is about 3 std money of heat (N2).
- Variety: weak. It is an escort and a page; the scan is the only new action, and Wrong Suspect uses it better. **Candidate to drop** (section 8).
- Build: small new code (M6 is shared).

**The Borrowed Gunship** (source: Panam's crew and the tank; rank 10; build: small new code, M9)
- Memorable: a crew lends you a weapon too big for you; their leader asks you to wait, and leaves if you do not.
- Source check: only partly verified. "Riders on the Storm" has a 24-game-hour limit to meet Panam ([PC Gamer](https://www.pcgamer.com/cyberpunk-2077-panam-palmer-romance-riders-on-the-storm/)). That the Basilisk is lent for one fight was not checked (section 9).
- Offer: a chain at a trade station. A nomad crew (a civilian side of no faction, like the Wayfarers' own allegiance of requirement 1369) asks for help against a corporate depot (`ChainDepot`).
- Play:
  1. Stage 1: meet the nomads 3,000 from the station (`Steps.Meet`). Their gunship, one tier above the system, joins the chooser's fleet for 10 game minutes. The players fly it like their own ship.
  2. The nomad leader says: "Wait for our signal. We hit the north side first." The signal comes 120 s after the players come within 3,000 of the depot. A clock on the objective line shows it.
  3. Hold fire until the signal (M4). A player shot within 2,000 of the depot before it: the nomads leave and take their gunship back. The depot fight goes on without them.
  4. After the signal, the nomads (3 ships) attack with the players.
  5. After the fight, the gunship's time runs out. A page: return it, or keep it.
- Endings:

| Choice | Now | Later |
|---|---|---|
| Return it | it leaves with the nomads (effect `leave`). 2× std money from the depot loot (it drops as crates, requirement 1142). | one sector later: the nomads hail with 40 fuel and 20 steel (a gift that floats loose, `DropNear`) |
| Keep it | the gunship stays in the chooser's fleet, with its crew | one sector later: a nomad raid of 3 ships, one tier above; and all ships of their side are hostile for the rest of the run |
| Fire early | the nomads leave with the gunship at once; the depot fight stays | none |

- Real things: the gunship is a real ship that the players fly. The signal is a clock with a real rule. The raid is real ships.
- Mechanics:
  - A ship that joins the fleet: **exists** (`Friendly/Join.cs`, requirement 1361).
  - A ship that leaves after a time: **exists** in shape (the debtor, requirement 1368; the effect `leave`).
  - A loan with a return: **new**, M9.
  - Hold fire until a signal: **new**, M4.
  - The depot: **exists** (`ChainDepot`).
- Numbers:

| Tunable | Default | Derivation |
|---|---|---|
| `LoanMinutes` | 10 | the Wayfarers' fight limit (`PayForwardFightMinutes`) |
| `LoanTierOffset` | +1 | strong for one fight; a +2 ship to keep is a run winner (N4) |
| `NomadSignalSeconds` | 120 | long enough to feel the wait; shorter than a Warning scout's arrival at heat 40 (finding 4: 4 min) |
| `NomadHoldRange` | 2,000 | in view of the depot, out of its guns |
| Return gift | 40 fuel, 20 steel | about one jump of fuel (finding 5) and a repair |
| Keep cost | a raid of 3 at tier +1, and a hostile side | the ship's value is about 1 TVM(T+1); the raid is the fight to keep it (N4: once per run) |

- Text:
  - Leader: "\"Take the Ironback. Wait for our signal. If you go early, we go home, and so does she.\""
  - Early: "\"You couldn't wait.\" The Ironback powers down and turns for home."
  - Keep: "The Ironback's crew looks at you, then at their leader's channel. They stay. Their people do not forget."
- Content: a `Chain` with a meet stage (`Steps.Meet`) and an outcome ★`Effects.Lend(gunship, minutes: 10)`, then a depot stage with ★`HeldFire(depot, 2000)` until `Clock >= 120`, then a page with ★`Effects.Return` or keep, and rows with flags.
- Variety: the players fly a ship that is not theirs, and the wait is the tension. No mission lends a ship.
- Build: small new code (M9; M4 shared).

### 4.3 The earlier ideas

These came from the coordinator thread before the Witcher and Cyberpunk list. Each one has a nearest source, and now a verdict.

| Idea | Pitch | Nearest source | Verdict |
|---|---|---|---|
| The Mole | a new crew member leaks your route; find and deal with them | Witcher 3 "Wrong Suspect" pattern | **Elsewhere:** it grew into The Infiltrator Director of [#398](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/398) "docs: brainstorm The Operation, a corporate Director per run". |
| Hot Potato | a "cursed" crate that adds heat, paid well one sector ahead | Cyberpunk, the Relic chip | **Keep:** design below. |
| Boarding Party | disable a courier, breach it, grab a data core | Cyberpunk gigs (infiltrate) | **Merged into Two Handlers (5.7).** The crew breach of spec 61 works only for own crew and their home ship, so "breach an enemy" is not real. The core comes out through the hold instead. |
| Cold Run | escort a ship with a damaged reactor through a sun's heat zone | Witcher 3 escort quests | **Dropped.** Escorts belong to the escort pacing work ([#435](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/435) "fix(missions): escorts keep pace with the players and wait sooner; ambush raiders spawn live; Close the Pass gives time to kill the convoy"), and Sundive already plays the sun. |
| Relay Saboteur | plant a device at a faction relay and hold it | Cyberpunk, sabotage gigs | **Merged into The Vault Job (5.8):** the Operator's relay outage. Alone, it is Hold the Pass. |
| The Decoy | a cheap hull with your transponder draws the hunters | Cyberpunk, the decoy in "The Heist" | **Dropped:** the event Decoy Run (EVENTS.md 26) is this. |
| Salvage Rights Dispute | two factions claim one wreck | Witcher 3, the noble feuds | **Dropped:** the mission Salvage Rights is this. |
| Smuggler's Ledger | a ledger of names, sell or blackmail across steps | Witcher 3, "Reason of State" | **Keep, low rank:** design below. |
| Last Stand Station | evacuate a falling outpost, limited by bunks | Cyberpunk, Phantom Liberty's evacuation | **Keep:** design below. |
| Ghost Signal | a derelict AI wakes and turns drones on you | Phantom Liberty, the lab hunt | **Merged into The Thing in the Hulk (4.1):** the purge wakes the drones. The event name Ghost Signal (EVENTS.md 16) stays with the event. |

**Hot Potato** (rank 8; build: small new code, M11 and M12)
- Offer: a trade station board mission, sector 1 to 4, "Unstable Cargo". The accept gives one **Volatile Isotope** (a mission item).
- Play:
  1. Carry the isotope to a buyer one sector ahead (a chain Arrival stage, `AfterSectors = 1`, a hand-over at a station there).
  2. While the isotope is aboard, heat rises by 1.5 a minute: "Its signature shows on every scope." The heat panel shows the extra rate.
  3. When the storage part that holds it breaks, the isotope blows: each player ship within 300 loses 0.3 of max health on its 6 nearest parts (the Cold Hulk blast rule). The job fails.
  4. The players can space it at any time (item action "Space the isotope"): the job fails, and nothing blows.
- Endings:

| Result | Now |
|---|---|
| Delivered | 8× std money, 2× std fame at the hand-over |
| Blown | hull damage, the job fails |
| Spaced | the job fails; no damage |
| Left behind | the mission ends (spec 78); no news, no pay |

- Real things: the isotope is an item in a storage slot. The heat rate and the blast are real.
- Mechanics: M11 (**extends** requirement 1116), M12 (**extends** the hulk blast of requirement 1126 to an item), the hand-over in an Arrival stage (**exists**, requirements 165, 1102).
- Numbers:

| Tunable | Default | Derivation |
|---|---|---|
| `IsotopeHeatPerMinute` | 1.5 | over a sector (17.5 model minutes) that is 26 heat, about 2.2 typical missions (N2) |
| Pay | 8× std money | 2.2 typical missions of money: 8 std. The pay buys the heat back (N2). |
| `IsotopeBlast` | 0.3 | the Derelict Survey Ship blast (requirement 2354) |
| `IsotopeBlastRadius` | 300 | `Events.HulkBlastRadius` |

- Text:
  - Offer: "Unstable Cargo. One isotope to <system>. It glows on every scope. Do not let it get hit."
  - Blast: "The isotope's bay ruptures. White fire across your hull."
- Content: a `Chain` with a station stage that gives the item, and an Arrival stage with `Steps.HandOver(isotope, buyer, page)`. The item has ★`Item.HeatPerMinute(1.5)` and ★`Item.Blast(0.3)`.
- Variety: a heat clock that the players carry. Co-op: one player carries it, the other keeps the fire off that ship.
- Build: small new code (two item fields).

**Smuggler's Ledger** (rank 20; build: small new code)
- Offer: the relic ship or a Magpies wreck holds one **Ledger** (an item) with a chance of 0.3.
- Play: the item action "Read the ledger" names the stations of one faction in the next two bands that paid the smugglers. Each named station shows a hail line while the fleet holds the ledger.
- Endings:

| Choice | Now | Later |
|---|---|---|
| Sell it to the corporation | hand-over at a corporate ally station: heat −20 | one sector later: 3 pirates come for the ledger's seller (`TollGuards`) |
| Blackmail a named station | "Your name is in a ledger." 1 money unit, at most 3 stations; reputation −0.5 with that faction each time | none |
| Return it to the smugglers | at a Smugglers' Den station (EVENTS.md 11): 2 money units | none |

- Mechanics: item action (**exists**, requirement 1111), hail lines with an item need (**exists**, requirement 769), a hand-over (**exists**).
- Numbers: heat −20 is 6 std money (N2); 3 blackmails pay 3 money units (2 std money) and cost 1.5 reputation; the smugglers pay 2 money units for no cost. Each choice is about 2 to 6 std money with a different price.
- Variety: weak. It is three hail lines. Keep it as a filler for the relic, or drop it (section 8).

**Last Stand Station** (rank 15; build: small new code, M16)
- Offer: the Station under attack event (spec 90 to 98). New: when the station's hull falls below 40 %, its evacuees hail the nearest player ship.
- Play:
  1. The page shows an option row: take 1 to N evacuees, where N is the free crew bunks of the players' ships in the system (requirement 1106).
  2. Each evacuee is 1 crew aboard (`Crew`), until a station of that faction takes them.
  3. At the first station of that faction (this system or later), its comms show "Drop off the evacuees.": the evacuees leave the ship alive (`CrewLeaves`, requirement 1109).
- Endings: each evacuee pays 0.3 money units and 0.25 std reputation at the drop-off. An evacuee can stay as crew: then no pay. A station of that faction that the players never reach: the late pay rule pays part (spec 78).
- Real things: crew aboard need bunks. The station's hull is real. The players can build bunks during the fight.
- Mechanics: Station under attack (**exists**), bunks (**exists**), crew that leave alive (**exists**), a hull share condition on a station (**new**, M16), a hail line at a later station (**exists**, requirement 769).
- Numbers: 0.3 money units per evacuee (0.2 std money); 10 evacuees pay 2 std money and 2.5 reputation, about one mission's money. `EvacuateHullShare` 0.4: the station is in real danger.
- Variety: the rescue is limited by bunks, so the players build for it. Co-op: two ships have more bunks.

## 5. Deep dives

### 5.1 The Buyback (rank 1)

**Source.** Cyberpunk 2077, "The Pickup". A gang holds a stolen military robot. A corporate agent gives you a credit chip to buy it, and the chip carries a virus. You pick how to get the robot: pay with the chip, pay with your own money, warn the gang about the virus, or shoot your way in. Each choice decides who is your friend after.

**Hot Cargo version.** A pirate crew took a corporate prototype core. A corporate agent hails you with an offer: buy it back for the corp, with the corp's credit chip.

**Steps.**
1. A corporate agent's ship hails. It gives you a **Credit Chip** item (a mission item, requirement 1100). The offer text says that the pay is a heat cut.
2. The pirates sit at their base in the same system. Their leader's ship hails with a price.
3. You choose how to get the core (table).
4. Hand the core to the agent's ship (hand-over, requirement 1102).
5. One step later, the result comes back (an Arrival stage).

**Choices and outcomes.**

| Approach | Now | Later (Arrival stage, 1 step on) |
|---|---|---|
| Pay with the chip | the core, heat −20 | the pirates find the tracer in the chip: a pirate fleet hunts you |
| Pay with your own money | the core, heat −20; the chip is yours, and its tracer adds heat until you space it or a fence buys it | the pirates remember a fair deal: they fight beside you once |
| Tell the pirates about the tracer | they give you the core for free; the corp agent is angry: heat +15 | the agent sends a corporate patrol, and the pirates warn you first |
| Take it by force | a fight at the base; the core can break (Prototype Retrieval rules) | nothing more: no one is left to remember |
| Open the chip in the hold first | you see the tracer (a Tracer Beacon, requirement 1116) | it changes what you know, not the options |

**Reuses.** Tracer Beacon, the Sealed Case "open it in the hold" action (requirement 1115), hand-over, Prototype Retrieval, pirate base, chain pages, Arrival stages. **New.** The Credit Chip item; a pirate fleet that helps once.

**Callbacks and the line.** The result comes back as a chain Arrival stage, so it does not use one of the 4 callback slots. Correction: the pirates' help cannot be the memory `SparedPirate` today. Only an accepted surrender records it (requirement 2501). A page that records a memory is the mechanic M3 (section 6).

```mermaid
flowchart TB
  offer("Agent's offer: a chip with a hidden tracer") --> base["The pirate base: the leader's price"]
  base -->|pay with the chip| chip("Core, heat -20")
  base -->|pay with your money| own("Core, heat -20, keep the chip: it pings until spaced or sold")
  base -->|warn them| warn("Core for free, heat +15")
  base -->|attack| force["Fight at the base: Prototype Retrieval rules"]
  chip --> h1["later, Arrival +1: Pirate fleet hunts you"]
  own --> h2("later, Arrival +1: The pirates fight beside you once")
  warn --> h3["later, Arrival +1: Corporate patrol, with a pirate warning"]
  force -->|core intact| END1[END]
  force -->|core lost| END2[END: no pay]
  h1 --> END3[END]
  h2 --> END4[END]
  h3 --> END5[END]
```

**Why rank 1.** Four approaches, none always best. Each one costs something now or later. Almost every part exists.

#### The Buyback: grounded first version

**Source check.** In "The Pickup", Meredith Stout gives V a credit chip with 50,000 eddies and a virus. Paying Royce with the infected chip and no warning starts a fight with Maelstrom. A warning, your own money or a cracked chip lets you walk out. Guides disagree on when Militech storms the factory. Sources: [Fextralife](https://cyberpunk2077.wiki.fextralife.com/The_Pickup), [TheGamer](https://www.thegamer.com/cyberpunk-2077-the-pickup-all-branches-choices/), [TechRaptor](https://techraptor.net/gaming/guides/cyberpunk-2077-side-with-maelstrom-or-militech).

**What exists.**
- [code] The Sealed Case is an item whose action "Open the case" rolls its content, a Tracer Beacon among them (`mod/events/sealed_case.rules`, requirement 1115). The Credit Chip copies it with one fixed content: the tracer.
- [code] A hand-over gives its item on accept (1101) and takes it as a page `Cost` (1102). An outcome can turn the contact hostile (`ContactTurns = Hostile`, 1118).
- [code] A stage can recover an item from a source ship (`SourceShipTag`, 1107). A broken storage drops cargo 1:1 (requirement 2370).
- [code] Correction to the text above: a page cannot record the memory `SparedPirate`. Only an accepted surrender records it (requirement 2501). So the pirates' help comes as a chain Arrival stage.
- [spec] A page that sells a heat cut for money gets the falloff of requirement 2230. Keep the agent's heat cut a stage result, not a page price.

**Cheapest first version.** One chain in `mod/chains/chains.rules`, 2 stages, no pirate base:
1. Station mission "The Buyback". The accept gives the Credit Chip. A pirate leader and 2 guards wait 3,500 to 5,000 away (the `CarefulTargets` spawner shape). They stay neutral until the accept (requirement 2300). The leader's comms line "Talk price." opens `buyback_price`. Then the core goes to the station's broker (`GiveOnAccept = false`, `SourceShipTag` = the leader), then the pay.
2. Arrival stage, `AfterSectors = 1`. The result row picks by flag: `buyback_chip`, `buyback_own` or `buyback_warned`.
- Force path: the leader turns hostile. The core stays in its storage and drops when the storage breaks. No Prototype part in the first version.
- New code: one effect, `eject_cargo`. The contact pushes the source item out of its airlock as a loose crate. It makes the text of requirement 1142 a real action.
- New code: the chip pings heat while it is aboard, uncracked. Requirement 1116 gives that rule to the Tracer Beacon only; an item field for heat per minute extends it. Small.
- New rules: 2 items (Credit Chip, Cracked Chip), 1 page, 1 chain with 3 Arrival rows, strings. Art: 2 icons (`hot-cargo-part-art` skill).

**Numbers.**

| Value | Default | Why |
|---|---|---|
| Stage pay | 2× standard money and fame | the chain station stage rule (BALANCE.md, finding 10) |
| Price in own money | 1.2 event money units | the pirate price of BALANCE.md, finding 9: about a third of a typical mission |
| Chip tracer | `Events.TracerHeatPerMinute` (3) | the Tracer Beacon rule; no new number |
| Warn | heat +15 | about 1.3 typical missions of heat (11.8 each, BALANCE.md, finding 4) |
| Delivery | heat −20, as a stage result | about 1.7 missions of heat; not a paid cut |
| Pirate help | the `apprentice` hire, `Friendly.ApprenticeMinutes` (6) | reuse; one fight's worth |

Each value is a rules value first. Spec 65 lists how a rules value becomes a tunable.

**Sample pages.**
- Offer brief: "Pirates took a corporate prototype core. Buy it back with this chip. Do not ask what else is on the chip."
- `buyback_price`, on the leader: "The captain spins the core on one finger. \"Twelve thousand. Corporate money is fine. Corporate money is always fine.\""
  - "Pay with the corporate chip." (cost: the chip): "The captain slots the chip without a look. The core floats over on a tether."
  - "Pay with your own credits." (cost: 1.2 money): "\"Clean money. I like you.\" The core floats over. The chip stays in your hold."
  - "Tell them about the chip.": "The captain looks at the chip, then at you. \"Take the core. We owe you one.\" Somewhere, an agent marks your name." (heat +15)
  - "Take it.": the leader turns hostile.
  - "Not yet."
- Arrival, chip: "Every pirate band plays your hull number. The captain found what the chip did." (a pirate fleet)
- Arrival, own money: "Two pirate gunships drop in beside you. \"Heard you had trouble. One fight, then we're even.\"" (the hire)
- Arrival, warned: "A burst on a dead channel: \"Corporate patrol, one jump out, looking for you. Now we're even.\"" (a patrol 60 s later)

**Test plan.** New autotest `chains-buyback`, copied from `chains-later`:
1. `newgame`, `ev_set Enabled false`, `chain_force buyback`, `chain_tostation`, `chain_accept`. Expect `ev_res_yarden_zamir.credit_chip_gain == 1`.
2. `ev_contact_goto`, then `ev_comms contact Talk price.` and `ev_comms contact Pay with your own credits.` Expect the core loose next to the leader. `ev_take` it, `chain_tostation`, hand it over, expect `ev_handover == 1`.
3. `chain_pay`, `ev_arrive`, wait for `LaterDelaySeconds`. Expect the hire row and a hired ship.
4. A `save` and a `load` between the accept and the price page. One more test for each other choice.
- Co-op step `chains.buyback` in `tests/autotest-mp/coop-shared.txt`: the client picks the price. Both machines agree on the flag, the chip and the Arrival row.

**Co-op lockstep.** The price page is a shared choice (requirement 771). The chip goes to the accepting player's first ship with room (1101). `eject_cargo` runs in the choice input from sim state. The Arrival row reads chain flags, which are run state (172).

**Risks.** 2209: own money can look best, because no fight follows. The answer: the chip stays aboard and pings heat until the players crack it and space the tracer, and the price is real money. 2212: four choices and one hold action are the limit; keep the texts short.

**Mechanics.**
- Item hand-over with a page cost: **exists** (`Events/HandOverObjective.cs`, requirements 1101 to 1103).
- Item action with a fixed content: **exists** (the Sealed Case, requirement 1115).
- The chip's heat ping: **extends** the Tracer Beacon (requirement 1116). M11.
- The leader pushes the core out of its hold: **new**, small. M10.
- Two pirate gunships that fight beside the players once: **exists** (effect `apprentice`, requirement 1362).
- Arrival rows by chain flag: **exists** (`ChainModel.Match`, requirement 168).

**Content (spec 77).** A sketch. ★ marks a primitive that spec 77 does not have (section 11).

```csharp
sealed class Buyback : Story
{
    readonly Chain buyback = new();
    readonly Stage pickup = new(), echo = new();
    readonly Mission buy = new();
    readonly Item chip = new(), core = new();
    readonly Spawn leader = new(), guards = new();
    readonly Page price = new();
    readonly ChainFlag paidChip = new(), paidOwn = new(), warned = new();

    public override void Define()
    {
        // buy: offer spawns leader and guards 3,500 to 5,000 out (neutral until the accept, requirement 2300).
        // Steps: Recover(core, from: leader) -> HandOver(core, Places.OfferStation, broker page) -> CollectPay.
        // The leader's Hail page `price`: each choice sets a ChainFlag; "Pay with the chip" costs the chip;
        // every paid choice runs ★Outcomes.Eject(core, from: leader); "Take it" runs ContactTurns.Hostile.
        // chip: ★Item.HeatPerMinute(t => t.Events.TracerHeatPerMinute) until its action "Crack the chip".
        // echo: Arrival after 1 sector; rows by paidChip / paidOwn / warned spawn the pirate fleet,
        // run Effect(Effects.Apprentice) on two pirate gunships, or spawn the corporate patrol after a warning line.
    }
}
```

### 5.2 Clean Work (rank 6)

**Source.** Cyberpunk 2077 gigs. A fixer gives a job, and some jobs carry an optional goal: no kills, no alarm, keep the target alive. Meet it, and the pay is higher. The bonus makes you play the same job in another way.

**Hot Cargo version.** Not one quest: one rule for many missions. An offer can carry one bonus line. Meet it for +30 % money.

| Bonus | Check | Fits |
|---|---|---|
| Quiet: no hunter stage starts | no heat stage starts during the mission | Courier Job, Storm Survey, Sundive |
| Clean: no kills | no enemy ship becomes a wreck by your fire | Repossession, Prototype Retrieval |
| Fast: under N minutes | mission time | Salvage Rights, Sunside Ore |
| Whole: no ship lost | no player ship lost | Hold the Pass, Claim Jumpers |
| Kind: the escort takes no damage | escort hull health | escorts |

**Reuses.** Every mission; the contract terms (requirement 100 and later; 228 was a wrong reference) already add terms to offers, and a paid contract already pays a completion bonus (requirement 102). **New.** One bonus line, one check per bonus kind, and a "BONUS MET" or "BONUS LOST" line.

**Why it matters.** One small rule changes how many missions play. It is the best value per work in this list. It also fits "move on or burn" (requirement 2201): Quiet rewards a fast, calm job.

**Risk.** A bonus on every mission becomes noise. Put a bonus on about 1 offer in 3.

#### Clean Work: grounded first version

**Source check.** Many Cyberpunk 2077 gigs have an optional goal: "Remain undetected" or "Do not raise the alarm". Meet it, and a bonus waits at a drop point. Miss it, and the gig still pays its normal reward. One player reports a bonus of about 350 eddies on a 6,000 job. No source shows a "no one dies" goal. Sources: [Fextralife, Breaking News](https://cyberpunk2077.wiki.fextralife.com/Breaking_News), [GameFAQs board](https://gamefaqs.gamespot.com/boards/778998-cyberpunk-2077/79242468).

**What exists.**
- [code] A paid contract already pays a bonus at completion: `HotCargoContractBonus` (`src/HotCargo/Contracts/ContractBonusReward.cs`, requirement 102). It goes to the player who paid the fee. Clean Work adds a second bonus with a goal.
- [spec] The save keeps the accept time of a mission (TELEMETRY.md, `duration_s`).
- [code] The kill hook `CareerSimModeManager.OnShipJunked` is patched in 3 places (`Friendly/Apprentice.cs`, `Balance/FameCapHeat.cs`, `Telemetry/TelemetryPatches.cs`). [assumed] Vanilla records who made the wreck. Check this before the goal Clean.

**Fit rule, not a list.** The mission's objectives decide which goal fits. This replaces the "Fits" column of the table above:

| Goal | Fits a mission that | Check |
|---|---|---|
| Quiet | has any objective | no heat stage starts between the accept and the end |
| Clean | has no `DefeatShips` objective | no enemy ship becomes a wreck from player fire |
| Fast | has a `TimeLimit` | done in less than `FastShare` of the limit |
| Whole | spawns hostile ships | no player ship lost |
| Kind | has an escort objective (`HotCargoEscort`, `HotCargoMiningEscort`, `ProtectShips`) | the escort ends with at least `KindHullShare` of its hull |

**Cheapest first version.** Quiet and Fast only: both read run state that exists (the heat stage and the accept time). Clean, Whole and Kind come after.

**Numbers** (the `Contracts` tunables section):

| Tunable | Default | Why |
|---|---|---|
| `BonusGoalChance` | 0.33 | 1 offer in 3, so the bonus stays a surprise (risk below) |
| `BonusGoalPay` | 0.3 × the mission's money | 1 offer in 3 at +30 % adds about 10 % to mission money. Check it with the economy model (`hot-cargo-balance`) against the margin of BALANCE.md, finding 2. |
| `FastShare` | 0.5 | half the time limit |
| `KindHullShare` | 0.8 | the escort takes a few hits at most |

The Cyberpunk bonus is about 6 % of the job. +30 % is a design choice: the goal must change how players fly.

**Sample lines.**
- Offer, under the contract terms: "BONUS: Quiet. No hunter stage starts before the job ends: +3,000."
- Result: "BONUS MET: Quiet (+3,000)." or "BONUS LOST: a Hunt stage started."

**Test plan.** New autotest `contracts-bonus-goal`: force a Courier Job with the goal Quiet, finish it at heat 0, and expect the bonus at the pay. Run it again with heat set to 80 before the end: expect "BONUS LOST" and no bonus. Unit tests for the goal pick and the fit rule in a `*Model.cs` file (tests/TIERS.md).

**Co-op lockstep.** The goal comes from the terms roll, which the mission ID seeds (requirement 100), so every machine agrees. The checks read sim state. The bonus splits like mission money, or goes to the fee payer when the contract has a fee (requirement 102).

**Risks.** 2208: a bonus is a reward, not a fine, so it fits. 2201: Quiet rewards a short stay. Quiet must mean "no new stage", which one mission rarely starts on its own, so players do not avoid every mission.

**Correction: the goal Clean is out.** [code] Vanilla does not record who made a wreck. `CareerSimModeManager.OnShipJunked(Ship ship, int oldAllegiance)` gets only the ship and its old side; it pays kill fame when the wreck is in sight of team 0 and its old side was an enemy of a human player (`../.game/decompiled/Cosmoteer/Cosmoteer/Modes/Career/CareerSimModeManager.cs`). So "no kills by the players" has no source of truth. A variant that is true: "no ship of the mission's own spawns becomes a wreck" (every wreck counts, whoever made it). It fits Prototype Retrieval and Repossession, whose targets the players must keep whole anyway, so it adds little. Drop it.

**Mechanics.**
- Completion bonus on a contract: **exists** (`Contracts/ContractBonusReward.cs`, requirement 102).
- The goal on the offer, the checks and the result line: **new**. M2.
- Quiet reads the heat stage; Fast reads the accept time and the vanilla `TimeLimit`; Whole reads player ship losses; Kind reads the escort's hull. All four values **exist** in the run state or the vanilla mission.

**Content (spec 77).** ★`Mission.Bonus(goal, payFactor)` on a mission. The goals are conditions of 2631: Quiet is ★`Not(HeatStageStarted)` over the mission's clock; Fast is `Clock.Wall < share × TimeLimit`; Whole is ★`Fleet.None(Is(Wreck))`; Kind is ★`Hull(escort) >= share` (the `Hull(spawn)` text token exists in spec 77; a condition on it does not). The bonus pays through `Pay`, so it shows on the offer (2627).

### 5.3 Rogue Ship Bounty (rank 2)

**Source.** Cyberpunk 2077, the cyberpsycho sightings. A person whose implants broke them attacks everyone. The client asks you to take them alive, which is much harder.

**Hot Cargo version.** A station posts a bounty on a ship whose crew went mad. It attacks everything near it: you, traders, pirates.

**Steps.**
1. Accept at a station. The target shows on the map.
2. Find it. It fights anything near it, so it may already be in a fight.
3. Disable it: destroy its engines, or its reactor, or kill its crew below a share. The crew lives.
4. A station tug comes and tows it (the Rescue Tow of the Rescue Beacon, EVENTS.md 35).

**Outcomes.** Disabled: 3× std money. Destroyed: 2× (the grounded version below; the first numbers paid a kill less than a vanilla bounty). You can still salvage the wreck after a kill.

**Reuses.** The surrender check (requirement 567, lost health), Prototype Retrieval's careful targeting, the rescue tug. **New.** The "disabled" check: no working thrusters, or no working reactor. That check is the mechanic M1 (section 6): Two Handlers, Framed and Runaway Drones use it too.

**Callbacks and the line.** A disabled crew can come back healed and grateful: a new memory kind `Cured`, or it uses `Spared`.

```mermaid
flowchart LR
  offer["Bounty offer at a station"] --> find["Find the mad ship: it fights everything"]
  find -->|engines or reactor out| dis["Disabled: a tug tows it"]
  find -->|destroyed| dead["Destroyed"]
  dis --> pay2("Pay 2x, memory Spared")
  dead --> pay1("Pay 0.5x, salvage the wreck")
```

#### Rogue Ship Bounty: grounded first version

**Source check.** Regina Jones asks V to take each cyberpsycho down without a kill, so they can get treatment. A kill does not fail the job. Sources disagree on how much more a clean run of all 17 pays. Sources: [PowerPyx, Psycho Killer](https://www.powerpyx.com/cyberpunk-2077-psycho-killer-walkthrough/), [Steam discussion](https://steamcommunity.com/app/1091500/discussions/0/7098294290812793707).

**What exists.**
- [code] The hunter tactic Disable already finds the weapon and thruster parts of a target (`src/HotCargo/Tactics/DisableTargeting.cs`, requirement 46).
- [spec] The habit watch sums part health by kind: weapons, thrusters and core (`VulnerableParts`, requirement 1920). The disabled check can use the same split.
- [spec] The rescue tug is a civilian ship with no AI. It takes a ship on a tow line to a station (requirement 2352, `Events/RescueBeacon.cs`).
- [code] The delivery arrival rule completes a step when the hull reaches the target (`Missions/ShipDelivery.cs`, requirement 1877).
- [spec] Each mechanics mission has one spawner group with a spawn chance tunable (requirement 131).

**Cheapest first version.** A mechanics mission in `mod/missions/mechanics/sysgen_mechanics.rules` with a new objective, `HotCargoDisable`:
1. The target spawns with an allegiance of its own, hostile to all. [assumed] Vanilla allegiance rules let it fight pirates and traders too.
2. Disabled: no working thruster for `RogueDisabledSeconds`. Then the tug spawns and tows the target to the station. The tow arrival completes the step.
3. `ReceiveRewards` at the station, with the pay factor of the result.
4. A wreck before the tow completes the objective with the lower factor.
- Size: new code small to medium (the objective and a pay factor by result). Rules: 1 spawner group and strings.

**Numbers** (the `Mechanics` tunables section):

| Tunable | Default | Why |
|---|---|---|
| `RogueChance` | 0.3 | under the cap of 0.5 (BALANCE.md, finding 10); lower, because Prototype Retrieval is the other careful fight |
| `RogueDisabledMoneyFactor` | 3 | 1.5 times the kill pay for the hard way |
| `RogueKilledMoneyFactor` | 2 | the vanilla peer, a bounty, at its own tier (rule of BALANCE.md, finding 10) |
| Fame | 2× | the heat of a vanilla hunt |
| `RogueDisabledSeconds` | 5 | long enough that one lucky hit does not count |

**Sample lines.**
- Offer: "The crew of the <ship> stopped answering three days ago. It fires on everything. Bring it in alive: engines out, then our tug takes it."
- Tug, in chat: "Tug on the line. Hold it still. We take it from here."
- Result, disabled: "The <ship> drifts behind the tug. Someone aboard still bangs on the hull."
- Result, destroyed: "The station pays for the wreck. Less, and without thanks."

**Test plan.** New autotest `mechanics-rogue`, copied from `mechanics-prototype`. Force the offer (`Mechanics { RogueChance = 1 }` in a test tunables file; requirement 1700 rolls no random Hot Cargo missions in a test). Damage the target's thrusters with a new command, like `dip_damage`. Expect the disabled state, the tug, the tow arrival and 3× pay. A second case wrecks the target and expects 2×.

**Co-op lockstep.** The disabled state comes from part health in the sim tick. The tug spawn uses the sim random source. Add a step to `mp:coop-core`.

**Risks.** 2207: the rogue plays by the players' rules, with the same parts. 2211: the objective line must show "Thrusters: 2 of 6 working", or the disabled rule is silent.

**Concrete "mad" (new in this version).** The first version said "a ship whose crew went mad" and nothing more. What makes it real:
- **Its own side.** The target gets a new hostile side at spawn, the same call as a courier contact that turns: `AllocUniquePlayerIndex()` (`Events/HandOverObjective.cs`, `ContactReaction.Hostile`) [code]. Its AI searches 4,000 around its spot. So it fires at traders, pirates and the players alike. [assumed] A unique side is an enemy of every other side by the vanilla team rule; the hostile contact of requirement 1118 relies on the same rule for the players only. Check it against pirates and traders in the first test.
- **A victim in view.** A civilian trader (`Trader` spawn, `mod/events/spawns.rules`) spawns 800 from it, under fire. When the players arrive, they see what "mad" means.
- **Its comms.** Its hail line shows broken lines: "...don't let them in... the hull is talking..." (one page with only the free choice "Close the channel.").
- **Disabled means it gives up.** When it has no working thruster for `RogueDisabledSeconds`, its crew surrender (the vanilla AI surrender with its truce, the path of requirement 569). So it stops firing, and the tug can come. A rule that only stops the engines would leave a turret that shoots the tug.
- **The cure comes back.** A tow to the station records a new memory kind, `Cured` (M3). Its callback, "Clear Heads" (chance 0.4): the captain hails, gives one Rescue Beacon (the item of requirement 2351, it floats loose) and says a word to the patrols (heat −5).

**Mechanics.**
- Disabled check and the surrender: **new**. M1. The part kinds **exist** (`Tactics/DisableTargeting.cs`).
- Own hostile side: **exists** (`AllocUniquePlayerIndex`).
- Station tug and tow: **exists** (`Events/RescueBeacon.cs`, requirement 2352).
- Memory from a mission end: spec 77 allows it (2629); the kind `Cured` is **new**. M3.

**Content (spec 77).**
- Offer: `Offers.Board(Station.Military, t => t.Mechanics.RogueChance)`.
- Spawns: `Spawns.Ships(rogue)` with ★`OwnSide`; `Spawns.Ships(trader)` 800 from it.
- Step 1: ★`Steps.Disable(rogue, seconds: 5)`, `FailIf(Is(Wreck))`.
- Step 2: `Spawn(RescueTug)` and `Steps.Deliver(rogue, Places.OfferStation)` with `Roles.Towed`.
- Step 3: `Steps.CollectPay`.
- Rows: success `Remember(★Cured)`; fail by wreck: `End(Result.Success)` with `ScalePay(2/3)`.

### 5.4 The Benefactor (rank 3)

**Source.** The Witcher 3: Hearts of Stone. A polite stranger helps the hero when nothing else can, and later asks for three impossible things. The price was always the point.

**Hot Cargo version.** A plain courier ship with no faction hails you at the worst moment: heat at 90, a Strike wave on the way. "I can make this go away." Accept: heat drops to 20, and the wave turns back. He asks nothing now.

**The three asks.** Over the next steps, at a time you cannot predict, his courier hails again. Each ask is a clear deal (requirement 2206):

1. **Carry this.** A sealed case to a contact ahead. You may not open it. (Courier Job hand-over.)
2. **Do not fight that ship.** A named hunter is in the system. Let it go: no shot at it for 3 minutes. (A new "do not fire" check.)
3. **Give me one.** One tech unit. (`Need { Tech = 1 }`.)

**Refuse an ask:** he takes his price his way. A tech stack goes missing from one vault, with a chat line from him.

**Reuses.** The courier hand-over, flags with an age, tech costs. **New.** The "do not fire" check (M4). The first version named a `Favor` memory; the grounded version below uses run flags, so the asks use no callback slot. The same block is the favors of The Operation brainstorm ([#398](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/398) "docs: brainstorm The Operation, a corporate Director per run"), so it serves both.

**The line.** The asks come as Arrival stages, 1 step apart. A run that ends first never pays the last ask. That is the gamble.

**Pillar check.** Rare (requirement 2210): at most once per run, only above heat 80.

```mermaid
flowchart TB
  hail("The stranger: heat drops to 20, the wave turns back") --> a1("later, Arrival +1: Carry this")
  a1 -->|carry| c1["Hand-over to a contact ahead"]
  a1 -->|refuse| t1["He takes a tech stack"]
  c1 --> a2("later, Arrival +1: Do not fight that ship")
  t1 --> a2
  a2 -->|hold fire| a3("later, Arrival +1: Give me one")
  a2 -->|shoot it| t2["He takes a tech stack"]
  t2 --> a3
  a3 -->|give 1 tech| END1[END: the debt is paid]
  a3 -->|refuse| t3["He takes two"]
  t3 --> END2[END]
```

#### The Benefactor: grounded first version

**Source check.** In Hearts of Stone, Gaunter O'Dimm frees Geralt from a ship in return for a favor. The favor: grant three wishes of a third man, Olgierd von Everec, on O'Dimm's behalf. Olgierd picks the wishes so that they look impossible, so that O'Dimm cannot collect his soul. The text above says that the stranger himself asks three things; in the source, a third man sets them. Sources: [Wikipedia, Hearts of Stone](https://en.wikipedia.org/wiki/The_Witcher_3:_Wild_Hunt_%E2%80%93_Hearts_of_Stone), [Witcher wiki, Gaunter O'Dimm](https://witcher.fandom.com/wiki/Gaunter_O%27Dimm).

**Pillar check (new).**
- 2206 (clear deals): a price that the page hides breaks the pillar. The page must name the shape of the price: "three favors, one sector apart; a refusal costs a crate". Then it is a clear deal, and the gamble is whether the run ends first.
- 2230 (paid heat cuts): a cut of 70 heat for no money is larger than any paid cut. It is fine only because it is rare (2210): once per run, at heat 80 or more.
- 2209 (no dominant choice): near the end of a run the asks never come, so the deal is free. Gate it with `MinSectorsLeft = 3` (requirement 83).

**What exists.**
- [code] Tech costs (`Cost { Tech }`), flags with an age (`Need { FlagAges }`, as in The Magpies Return), and sectors left (`MinSectorsLeft`).
- [code] A page outcome can spawn a mission (`Spawn = TowMission` in Dead in Space). Ask 1 spawns a courier job variant.
- [spec] The duel's interference check: a player ship that fires within 400 of the partner (requirement 493, `PartnerInterferenceRange`). Ask 2, "do not fire at that ship", reuses the pattern for one named hunter.
- The asks are Arrival events with flags, not callbacks. They use none of the 4 callback slots.

**Cheapest first version.** 4 events in `mod/events/events.rules`, one new check:
1. `benefactor` (Arrival, `MinHeat = 80`, `MinSectorsLeft = 3`, `MaxPerRun = 1`): heat −70, flag `benefactor_debt`. A carrier ship hails (requirement 2420).
2. `benefactor_carry` (Arrival, `FlagAges` 1 sector): carry a sealed case to a contact (a spawned hand-over mission). Refuse: `Cost { Tech = 1 }`.
3. `benefactor_hold` (Arrival, 2 sectors): do not fire at the named hunter for 3 minutes. Fire: a crate.
4. `benefactor_last` (Arrival, 3 sectors): give one crate, or refuse and give two.
- A refusal is a choice with a tech cost, so the page shows the price. A fleet with fewer crates than the cost cannot pick it; keep one choice that costs one crate.
- Size: rules (4 pages, strings), and small new code (the hold-fire check).

**Numbers.**

| Value | Default | Why |
|---|---|---|
| `BenefactorMinHeat` | 80 | only in a hard spot: the Hunt stage is at 75 (BALANCE.md, finding 4) |
| Heat cut | −70 | from 90 to 20: about 6 typical missions of heat |
| Refusal | 1 crate, 2 for the last ask | a tech unit is worth 0.7 to 1.6 typical missions of money (BALANCE.md, finding 11), so 3 refusals cost about what the cut is worth |
| Hold-fire time | 180 s | one fight's length |

**Sample pages.**
- Hail: "A grey courier with no transponder matches your speed. \"Hunters at your back, a wave on the way. I can make that go away. Three small favors later, one at a time. Refuse one, and I take a crate.\""
- Accept: "\"Done.\" The wave's signal goes quiet. Your heat drops to 20."
- Ask 2: "\"A hunter called <ship> comes through here. Let it pass. Three minutes. Not one shot.\""
- Ask 3: "\"The last one is easy. One crate. You will not miss it.\""

**Test plan.** New autotest `events-benefactor`: set heat 90, `ev_open benefactor`, choose the deal, and expect heat at most 25 and the flag. `ev_arrive` twice with a `save` and a `load` between, and expect each ask in order. Fire at the named hunter in ask 2 and expect one crate gone. Co-op step `events.benefactor` in `tests/autotest-mp/coop-friendly.txt`: the client takes the deal; both machines agree on heat and flags.

**Co-op lockstep.** Every page is a shared choice (771). The flags and the hold-fire timer are run state that the sim tick changes.

**Risks.** 2212: the asks must read alone, in one line each, since the players may not remember the deal. Each page starts with "The courier is back."

**Mechanics.**
- Heat gate, sectors left, flags with an age, tech costs: **exist** (`Need { MinHeat; MinSectorsLeft; FlagAges }`, `Cost { Tech }`, `src/HotCargo/Events/EventRules.cs`) [code].
- A page that spawns a mission: **exists** (`Spawn = TowMission` in Dead in Space).
- Hold fire on one ship for a time: **new**. M4. The pattern **exists** in the duel (`Interferer` in `Friendly/Scientist.cs`, 400 range).

**Content (spec 77).** Four pages. The deal: `Beat.OnArrival` with `Need.MinHeat(80)`, `MinSectorsLeft(3)`, `MaxPerRun = 1`; outcome `Heat(-70)`, `SetFlag(benefactor_debt)`. Each ask is an Arrival page with `Need.FlagAge(benefactor_debt, n)`. Ask 1 spawns a hand-over mission (`Offers.FromOutcome`). Ask 2 is a mission with one step: `Steps.Stay`-like wait with ★`HeldFire(hunter, radius)` for 180 s, `FailIf` a shot (the refusal cost then applies). Ask 3 is a page with `Cost { Tech = 1 }` and a refusal with `Cost { Tech = 2 }`.

### 5.5 The Missing Family (rank 5)

**Source.** The Witcher 3, "Family Matters". A rough lord asks you to find his wife and daughter. On the way you learn that they fled from him, and why. The quest ends with a choice where every option hurts someone.

**Hot Cargo version.** A station master pays you to find a missing yacht with his family aboard.

**Steps.**
1. Station offer. Pay is high.
2. In the next system, a wreck of the yacht's escort. Its flight recorder (Sundive rules) shows that the yacht turned off its transponder by choice.
3. In the system after, the yacht sits in a Deep Space storm eye or hides in a belt. The family hails: they fled from him.
4. You choose.

**Choices and outcomes.**

| Choice | Now | Later |
|---|---|---|
| Bring them back | big pay, his station's faction +2 reputation | an Arrival stage: the daughter, now crew on a hunter, bluffs you once (a bluff that cannot fail) |
| Let them go and lie | small pay | 30 %: his hunters find out, and a hit squad comes (Arrival) |
| Tell him the truth | no pay | his faction −1 reputation, and the family joins you as crew (+2 crew) |

**Reuses.** Flight recorder, Arrival stages, hand-over, a chain at one station (CHAINS.md). **New.** A yacht that hides in an archetype hazard.

**The line.** Steps 2 and 3 are in systems ahead. If the line passes step 3's system first, the yacht is lost, and the station master blames you (Arrival stage, reputation −1).

**Overlap.** The flight-recorder trail is close to The Black Box (CHAINS.md 3.6). Keep the two apart: The Black Box is about corporate data, this one is about people.

```mermaid
flowchart LR
  offer["Find the yacht: station offer"] --> wreck["Arrival +1: the escort wreck and its recorder"]
  wreck -->|recorder read| hide["Arrival +1: the yacht in a storm eye"]
  wreck -->|the line passes the yacht| blame("later: he blames you, reputation -1")
  hide --> choice("The family's plea")
  choice -->|bring back| back("Big pay, reputation +2")
  choice -->|lie| lie("Small pay")
  choice -->|truth| truth("No pay, +2 crew, reputation -1")
  back --> bluff["later: the daughter's free bluff"]
  lie -->|30 %| squad["later: hit squad"]
  lie -->|70 %| END1[END]
  truth --> END2[END]
```

#### The Missing Family: grounded first version

**Source check.** The Baron's wife Anna and daughter Tamara were not kidnapped. They fled from him because he beat them. The ending is decided by a choice in another quest, "The Whispering Hillock": kill the spirit and Anna lives, sick, and the orphans of the bog die; free it and Anna dies, the Baron hangs himself, and the spirit destroys Downwarren. No option avoids a tragic end. Sources: [PC Gamer, Family Matters](https://www.pcgamer.com/the-witcher-3-family-matters-best-ending-choices/), [Game Rant, The Whispering Hillock](https://gamerant.com/witcher-3-should-you-save-or-kill-tree-spirit-whispering-hillock/).

**What this changes.** In the source, the ending of one quest comes from a choice in another. Hot Cargo can do the same: The Thing in the Hulk sets an event flag, and this chain's last row reads it. [code] Today a chain result row reads only its own chain's flags (`ChainRunner.cs`, `ChainModel.Match`), and event flags are a separate store. So the link needs small new code: a row condition on an event flag.

**What exists.**
- [spec] Run map: the station master's station is behind after one jump (requirement 2557). "Bring them back" cannot fly there. The fix: hand the family to the station master's courier in the yacht's system. The pay waits at a station of that system (requirements 2252, 2567).
- [code] `HotCargoFindLair` draws a search circle round any tagged ship (`LairTag`, `src/HotCargo/Worlds/FindLairObjective.cs`). The yacht reuses it. The calm eye in an ion storm exists only in Deep Space systems (requirement 224); elsewhere the search circle alone.
- [code] Recover the escort wreck's flight recorder (`SourceShipTag`, requirement 1107).
- [code] Crew with bunks (`Crew`, `Need { Bunks }`, requirement 1106).

**Cheapest first version.** One chain, 3 stages:
1. Station mission "The Missing Yacht": scan the yacht's last beacon in this system (one `HotCargoSurvey` marker, requirement 136, needs a sensor array). The result row: "The trail points ahead."
2. Arrival stage, `AfterSectors = 1`: the escort's wreck holds the recorder. Recover it. The stage page "The Recording": the yacht turned off its transponder by hand.
3. Arrival stage, `AfterSectors = 0`: the yacht in a search circle. In range, its comms show the family's page.
- If the lockdown line passes stage 3's system first, the result is `lost`: the master blames the players (reputation −1).
- Size: rules (1 chain, 3 missions, 2 pages, a yacht and a wreck spawn, strings). The daughter's free bluff needs small new code; leave it out of the first version.

**Choices and numbers.**

| Choice | Now | Later |
|---|---|---|
| Hand them to his courier | 3× standard money, reputation +2 with his faction | none in the first version |
| Let them go and lie | 1× standard money | 30 %: flag `family_lied`. An Arrival event 1 sector later: his hunters come (`FlagAges`). |
| Take them aboard | no pay, +2 crew (`Need { Bunks = 2 }`), reputation −1 | none |

Why: stages 1 and 2 pay as chain station stages (2×). The last page pays more for the cruel choice, so the choice costs something.

**Sample pages.**
- Offer: "The station master's yacht went dark two jumps ahead. His wife and daughter are aboard. He pays well. He does not say why they left."
- "The Recording": "The recorder plays a woman's voice: \"Transponder off. Now. Before he sees.\""
- The family: "A girl answers the hail, her mother behind her. \"If you are his, shoot us now. We are not going back.\""

**Test plan.** New autotest `chains-family`, copied from `chains-later`: `chain_force missing_family`, `chain_tostation`, `chain_accept`, the scan, `ev_arrive`, `ev_take` the recorder, `chain_goto` to the yacht, `ev_comms contact` with each choice in its own case. Expect the pay, the crew and the flag. A case that skips stage 3's system expects `lost`.

**Co-op lockstep.** The 30 % roll happens in the choice input from the sim random source (requirement 74). The pages are shared choices.

**Risks.** 2204: 3 stages over 2 sectors is the upper end for a short run. 2211: the hunters of the lie path must name their cause: "His hunters found the yacht. They know you lied."

**Mechanics.**
- Chain Arrival stages, item recovery, bunks and crew: **exist** (requirements 165, 1107, 1106).
- The yacht: a small civilian design. **New content**: a mod design `hc_yacht` (spec 76): a control room, 2 crew quarters, a reactor, small thrusters, no weapons. A vanilla civilian built-in ship works too, but its size reads as a freighter, not a family's yacht.
- The search circle: **exists** (`Worlds/FindLairObjective.cs`).
- The link to The Thing in the Hulk: a chain row that reads a run flag. **New**, small (section 11, P16). Today a chain row reads only its own chain's flags (`ChainModel.Match`) [code].

**Content (spec 77).** A `Chain` with three stages. Stage 1: `Steps.Stay(beacon, needs: sensor array)` (the Survey shortcut). Stage 2, `Arrival(1)`: `Steps.Recover(recorder, from: escortWreck)` and the page "The Recording". Stage 3, `Arrival(0)`: `Steps.Reach(Places.Search(yacht, r))`, then the yacht's Hail page with three choices. Rows: `HandOver`-like page effect for "Hand them to his courier", `Crew(2)` with `Need.Bunks(2)`, and `Roll(0.3)` that sets `family_lied` for the later hunters. ★ Row condition `IfFlag(lattice_carried)` changes the family's plea text (P16).

### 5.6 Hunter's Contract (rank 11)

**Source.** The Witcher 3, the monster contracts. You read the tracks, learn what the beast is, prepare the right oil and bomb, then fight it where you choose.

**Hot Cargo version.** A bounty on one named raider ship, one tier above the system. It moves through the systems ahead.

**Steps.**
1. Accept at a station. The raider is named, its loadout is "unknown".
2. Its old wrecks lie in this system and the next. Scan each with a sensor array (Storm Survey rules). Each scan reveals one line: "lasers burned through 2 m of armor" (it uses lasers), "missile holes on the left side" (it attacks from its left), "it never fought in a cloud" (it avoids nebulae).
3. You pick when and where to fight it. Refit if you want; it is never required (requirement 2208).
4. It fights with its real loadout. A prepared player wins faster.

**The mirror.** Enemies learn how you fight (`spec/67-enemies-learn.md`). This quest is the same rule pointed the other way: you learn how it fights.

**Reuses.** Wrecks, sensor scans, careful targeting, enemies that learn (its "habits" data shape). **New.** A named raider design with 3 readable traits.

**Grounding.** [spec] Spec 67 already has the three traits, pointed the other way: kite, part focus and cloud use (requirement 1920). A prepared ship that knows the players fight from clouds holds outside the nebula (requirement 1926). So the raider can be a ship with a fixed report of its own habits, and each wreck scan shows one of them. "It never fought in a cloud" becomes a real rule: it does not follow into a nebula. Size: medium (a fixed report for one ship, and a scan that reveals it).

**Co-op.** One player scans while the other guards. It gives a scout role.

```mermaid
flowchart LR
  offer["Bounty: a named raider"] --> scan1["Scan wreck 1: one trait"]
  scan1 --> scan2["Arrival +1: scan wreck 2: one more trait"]
  scan2 --> pick{"Fight where?"}
  pick -->|in a cloud it avoids| fightA["Fight on your terms"]
  pick -->|on its path| fightB["Fight on its terms"]
  scan1 -.->|skip the scans| fightB
  fightA --> pay("Pay 2x, its unique wreck")
  fightB --> pay
```

#### Hunter's Contract: grounded first version

**What exists.**
- [code] The habit report shape and the cloud hold: a prepared ship with the habit "cloud use" does not follow a player ship into a nebula; it holds `CloudEdgeMargin` (300) outside the edge (requirement 1926, `Ai/AiLearn.cs`). The reports live in `RunState.AiReports` by personality group.
- [code] The patrol listen: a sensor array button, a range of 1,500, a progress bar of 8 s, a stop on combat (requirements 1122, 1123).
- [code] The Hunter Recorder: an item whose action cuts heat by 25 (requirement 2355, `Events/HunterRecorder.cs`).
- [code] Mod designs that content names (spec 76, `Core/ShipDesigns.cs`).

**What the traits are.** Each trait is a real fact about the raider, so a scan never lies and a prepared player gains for real:

| Trait | What it is in the game | What a prepared player does |
|---|---|---|
| Weapon kind | the design's weapons: lasers, missiles or ion beams | shields against lasers; point defense against missiles; spread out against ion beams |
| Weak side | the design has armor on one side only | attack the bare side; the side profile of requirement 1030 turns its armored side toward the players, so it takes work |
| Cloud | its group report holds "cloud use" from the start | fight from a nebula: it holds outside, and a long-range player ship wins |

The raider is one of 3 designs (`hc_raider_laser`, `hc_raider_missile`, `hc_raider_ion`), picked by the offer roll. Each design has the weak side built in. The cloud trait is set by the offer roll with chance 0.5.

**Cheapest first version.** A chain at a military station, 2 stages:
1. Station mission "Contract: <raider>". A victim wreck (a signal wreck spawn, like `HunterWreck`) lies in this system. Scan it (M6, 8 s, 1,500): one trait line. The raider is not here.
2. Arrival stage, `AfterSectors = 1`: a second wreck (a second trait) and the raider, which patrols 3 places (an asteroid field, a lane, a nebula edge). Its area shows as a search circle of 3,000. Kill it: its wreck holds one Hunter Recorder.
- Size: small new code (M6, the fixed report at spawn), and 3 designs.

**Numbers.**

| Tunable | Default | Derivation |
|---|---|---|
| Pay | 3× std money, 2× std fame | N1 gives 2× for a fight; +1× for the tier above: a vanilla bounty spawns 1 to 4 tiers above and shows that money (finding 10) |
| `RaiderTierOffset` | +1 | strong enough that preparation matters, not a Strike |
| `RaiderCloudChance` | 0.5 | half of the raiders give the nebula answer; the other traits always show |
| `WreckScanSeconds`, `WreckScanRange` | 8, 1,500 | the listen (requirement 1123) |
| Trophy | 1 Hunter Recorder | heat −25, about 7 std money (N2): the reward for the hard way |

**Sample text.**
- Offer: "Contract: the <raider>. One tier above anything here. It leaves wrecks. Read them before you meet it."
- Scan lines: "Laser scoring, deep and clean. It burns, it does not blast." / "Every hole on the port side. Its starboard is bare." / "It never fought in a cloud. Not once."
- Kill: "The <raider> breaks up. In its hold: the recorder of its last hunt."

**Test plan.** Autotest `chains-contract`: force the chain, scan the first wreck (the new scan command), expect one trait line and a run flag; `ev_arrive`; expect the raider and the second wreck; put a player ship in a nebula with the cloud trait set and expect the raider to hold at the edge (the `ai-learn` check of requirement 1926); destroy it and expect a Hunter Recorder in its wreck. Co-op step: the client scans; both machines show the same trait.

**Co-op lockstep.** The trait pick uses the offer roll (the mission ID seeds it). The scan is an MP input like the listen (`HotCargoPatrolListen`). The fixed report is run state at spawn.

**Risks.** 2207: the raider plays by the rules of every prepared ship (spec 67); the only special thing is that its report is set at spawn. Name that exception in its spec. 2208: preparation is never required; an unprepared fight is the same fight.

### 5.7 Two Handlers (rank 4)

**Source.** Cyberpunk 2077: Phantom Liberty. You work for two handlers who need each other, until each asks you to betray the other. The one you betray becomes your enemy, and the story splits.

**Hot Cargo version.** A corporate defector and a corporate internal-affairs agent both want one data core.

**Steps.**
1. The defector hires you: grab the data core from a corporate courier (careful targeting: disable, do not destroy).
2. On the way back, the agent hails: "Bring it to me instead. I clear your record."
3. You choose. Each choice is a clear deal on its page.

**Choices and outcomes.**

| Give the core to | Now | Later |
|---|---|---|
| The defector | money, she joins as crew (+1) | a memory `Betrayed` (the agent): a corporate patrol that knows your route |
| The agent | heat −20, 1× std money (the grounded version below; −40 was worth more than the defector's pay, N2) | the defector's friends come for you (like Okafor's Friends, CHAINS.md 3.2) |
| Neither: sell it to a fence | 3× std money | both come, one step apart |

**Reuses.** The courier hit, hand-over, the Quiet Defector chain's shape, callbacks. **New.** A memory `Betrayed`, so the callback says "You chose her at <system>."

#### Two Handlers: grounded first version

**What exists.**
- [code] The courier design `hc_courier` (17 parts, no weapons, a cargo bay; `Missions/MissionArea.cs`, requirement 1891).
- [code] Item recovery from a source ship (`SourceShipTag`, requirement 1107), with the storage bay that a ship without storage gets (requirement 2354).
- [code] A contact that turns hostile or leaves (`ContactTurns`, requirement 1118).
- [code] The corporate cutter that hails (`CustomsCutter` spawn, the Corporate Checkpoint event).
- [code] Crew aboard with a bunk need (`Need { Bunks }`, `Crew`, requirement 1106).

**Cheapest first version.** One chain, 2 stages:
1. Station mission "Quiet Data" at a trade station. The defector, Ilse Varn, waits in a small civilian ship 2,000 from the station. The corporate courier flies a lane 4,000 away with 2 escorts. Disable the courier (M1): its crew surrender and push the **Data Core** out of the airlock (M10). Tractor it in.
2. At the pickup, a trigger spawns the internal-affairs cutter 1,500 from the players (`Later(60)`). It hails: "Bring it to me instead. Your record goes away."
3. Two hand-over lines are open at once: Ilse's ship and the cutter. The first hand-over decides. The other contact reacts in the world:
   - core to Ilse: the cutter turns hostile (`ContactTurns = Hostile`) and fights;
   - core to the cutter: Ilse's ship jumps out (`ContactTurns = Leaves`).
4. Arrival stage, `AfterSectors = 1`: the result row picks by flag.

**Choices and numbers.**

| Give the core to | Now | Later (Arrival +1) |
|---|---|---|
| Ilse | 2× std money; she joins as 1 crew (`Need { Bunks = 1 }`); the cutter fights | memory `Betrayed` (M3), or a chain row: a corporate patrol that knows the route (`CorporatePatrol`) |
| The cutter | heat −20, 1× std money | Ilse's friends: 3 pirates (`TollGuards`), "She trusted you." |
| A rival station (keep it, sell it later) | 3× std money at a rival station (the fence of requirement 644, a hand-over line there) | both: the patrol, then the pirates one sector after |

Why: the money path pays N1 plus a crew member; the cutter path trades 1× money for 20 heat (6 std money, N2), so both are close. The fence pays the most and brings two fights.

**Sample text.**
- Offer: "Quiet Data. A corporate courier carries a core that Ilse Varn wants. Stop the courier. Do not break it."
- Cutter: "\"Internal affairs. That core is evidence. Bring it to me, and your record goes away. Bring it to her, and you are in it.\""
- Ilse: "\"They will say anything. I wrote half of what is on that core.\""
- Later, Betrayed: "A corporate patrol drops in on your exact course. Someone gave them your route."

**Test plan.** Autotest `chains-handlers`: force the chain; disable the courier with a damage command; expect the core loose beside it; `ev_take`; expect the cutter after 60 s; hand the core to each contact in its own case; expect the other contact's reaction and the flag; `ev_arrive` and expect the row. Co-op step: the client hands the core over; both machines agree on the reaction.

**Co-op lockstep.** Both hand-over pages are shared choices (requirement 771). The first completed input wins; the second line closes in the same tick (the hand-over objective ends). The eject runs in the sim tick.

**Risks.** 2206: each hand-over is a clear deal on its page. 2211: the other contact's reaction shows at once, as a ship that fights or jumps out.

### 5.8 The Vault Job (rank 19)

**Source.** The Witcher 3: Hearts of Stone, the vault heist. You need a crew. Each specialist asks a favor before they join. During the heist each role must work, or the job fails.

**Hot Cargo version.** A corporate vault station in a system ahead holds 2 tech units. Recruit 3 ships in the systems before it.

**The crew.**

| Role | What it does in the heist | Its favor first | Reuses |
|---|---|---|---|
| The Operator | a relay outage: no heat gains and no wave for 90 to 120 s | deliver 30 coil to her ship | relays, the outage (requirement 920) |
| The Tug | pulls the vault container clear | escort it past raiders | tow, escorts |
| The Gunship | draws the station's guards away | pay its debt (The Debtor, requirement 1367) | hire |

**The heist.** The roles must happen in order: the Operator cuts the calls, the Gunship pulls the guards, the Tug pulls the vault. A role that fails starts a hunter wave at once. Missing a role: the job is still possible, but loud.

**Co-op.** Each player can lead one role. The best co-op quest in the list.

**Cost.** High, but in small parts: the depot exists, and the roles use M4, M9, the tow and the outage (grounded version below). Build it after M4 and M9 exist.

```mermaid
flowchart TB
  start["Find the vault station: a tip ahead"] --> r1["Recruit the Operator: her favor"]
  start --> r2["Recruit the Tug: its favor"]
  start --> r3["Recruit the Gunship: its favor"]
  r1 & r2 & r3 --> heist{"The heist"}
  heist -->|all roles in order| clean("2 tech, no wave")
  heist -->|a role failed| loud("A hunter wave at once")
  loud -->|vault pulled clear| some("2 tech, heat +25")
  loud -->|vault lost| none("Nothing")
```

#### The Vault Job: grounded first version

**Shape.** A chain of 3 sectors. The heist is the last stage. The crew is recruited in the two stages before it. The Double Cross (4.1) and the Relay Saboteur (4.3) merge here.

**The crew, with real roles.**

| Role | Favor first (stage 1 or 2) | In the heist | Mechanic |
|---|---|---|---|
| The Operator | deliver 30 coil to her ship (a goods hand-over, requirement 2384) | a relay outage of 120 s: no heat gains, no wave (requirement 920) | effect `outage` from content: **extends** `Pursuit/Outage.cs` (`Outage.Start`) |
| The Gunship | pay its debt: 1.5 money units (the debtor price, requirement 1367) | it joins for the heist (M9) and pulls the guards: the depot's patrol chases it | M9; the depot patrol is the `CorporatePatrol` spawn |
| The Tug | escort it past one raid (`Steps.Meet`, `Steps.Deliver`) | it takes the vault container on its tow line and flies it to the exit relay | tow: **exists** (requirement 2352) |

Two candidates per role, from the source check: a quiet Operator (her outage starts at once, but lasts 90 s) or a loud one (120 s, but she needs 20 s to start, and a shot during them starts the alarm). The players pick one candidate per role on a page.

**The heist.**
1. The vault is a depot (`ChainDepot`) with a sealed container: a cache ship with 2 tech crates beside it (`SpawnLoot` of spec 77, in [#440](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/440) "feat(stash): a found stash is a cache ship with real cargo; the mission pays fame only": tech floats beside the container).
2. **The alarm is a hold-fire rule** (M4). A player shot within 3,000 of the depot before the outage starts sounds the alarm: the heat stage response Hunt (requirement 190) jumps in at once.
3. The order: the Operator's outage, then the Gunship's lure (the patrol leaves the depot after it), then the Tug's tow. The objective line shows each role and its state.
4. The Tug reaches the exit relay with the container: the 2 crates are the players'. They can also grab the crates by hand and skip the Tug: louder and slower.

**The turn (The Double Cross).** At the split, the Gunship hails: "All of it, or I sell your route." Chance 0.35, rolled at the recruit and shown as a tell on its page ("It counts your crates twice."). Choices: give 1 crate (it leaves); refuse (it turns hostile, M9 ends at once, and the patrol it lured comes back); pay 2 money units (it leaves).

**Numbers.**

| Value | Default | Derivation |
|---|---|---|
| Vault | 2 tech crates | N3: 2 tech units are about 8 std money; three stages at N1 pay 6 std money, so the vault pays a bit more for a large job |
| Alarm range | 3,000 | out of the depot's gun range, in view |
| Outage | 90 s quiet, 120 s loud | `Pursuit.OutageSeconds` (120); the quiet candidate trades time for a safe start |
| Turn chance | 0.35 | about one heist in three; low enough that the recruit is still worth it |
| Favor costs | 30 coil; 1.5 money units; one escort | each is about 1 std money or one short job |

**Size.** A new system in sum, but each part is small: a role page, the outage effect, M4, M9, the tow and a depot that exists. Build it after M1, M4 and M9 exist.

**Co-op.** One player escorts the Tug while the other flies the lure with the Gunship. The best co-op quest in the list.

**Risks.** 2204: 3 sectors is the upper end for a short run; the recruit stages are optional (each missing role makes the heist louder, not impossible). 2212: three roles and an alarm need short lines; the objective line carries the state.

## 6. Mechanics

Several quests need the same mechanic. This section defines each one once. Build a mechanic with its first quest (section 7); then the next quest that uses it is cheaper.

Each entry: the rule, its mark (exists, extends or new), why it is fun, how the player learns it, and its risks. The risks check three things: the design pillars (`spec/02-design-pillars.md`), co-op lockstep (sim random only, shared choices, sim ticks; CLAUDE.md, Co-op determinism), and balance (the units of section 4.0).

```mermaid
flowchart LR
  M1["M1 Disabled"] --> rogue[Rogue Ship Bounty]
  M1 --> hand[Two Handlers]
  M1 --> framed[Framed]
  M1 --> drones[Runaway Drones]
  M4["M4 Hold fire"] --> bene[The Benefactor]
  M4 --> gun[The Borrowed Gunship]
  M4 --> vault[The Vault Job]
  M13["M13 Duel step"] --> ring[The Ring]
  M4 -. same code .- M13
  M6["M6 Scan a target"] --> contract[Hunter's Contract]
  M6 --> suspect[Wrong Suspect]
  M6 --> puppet[The Puppet]
  M9["M9 Loan ship"] --> gun
  M9 --> vault
  M10["M10 Eject item"] --> buy[The Buyback]
  M10 --> hand
  M11["M11 Item heat per minute"] --> buy
  M11 --> framed
  M11 --> potato[Hot Potato]
  M11 --> hulk[The Thing in the Hulk]
  M8["M8 Closed door"] --> hulk
  M3["M3 Memory kinds"] --> rogue
  M3 --> hand
  M2["M2 Bonus goal"] --> clean[Clean Work]
```

| # | Mechanic | Mark | Size | Quests |
|---|---|---|---|---|
| M1 | Disabled, and the surrender | new; the part kinds exist | small | Rogue Ship Bounty, Two Handlers, Framed, Runaway Drones |
| M2 | Bonus goal on an offer | extends the contract bonus | small to medium | Clean Work |
| M3 | Memory from a page or a mission end, new kinds | extends spec 72; spec 77 has `Remember` | small | Rogue Ship Bounty (`Cured`), Two Handlers (`Betrayed`) |
| M4 | Hold fire | extends the duel's interference check | small | The Benefactor, The Borrowed Gunship, The Vault Job |
| M5 | Read by place | extends item action handlers | small | The Recorder Layers |
| M6 | Scan a target | extends the patrol listen | small | Hunter's Contract, Wrong Suspect, The Puppet |
| M7 | Named ship with readable traits | extends spec 67 and spec 76 | small, plus designs | Hunter's Contract, The Ring (optional) |
| M8 | Closed door | extends station refusals | small | The Thing in the Hulk |
| M9 | Loan ship | extends join and the debtor's timer | small | The Borrowed Gunship, The Vault Job |
| M10 | Eject an item from a contact | extends `DropNear` | small | The Buyback, Two Handlers |
| M11 | Item heat per minute | extends the Tracer Beacon | small | The Buyback, Framed, Hot Potato, The Thing in the Hulk |
| M12 | Volatile item | extends the hulk blast | small | Hot Potato |
| M13 | Duel step | extends the scientist duel | small | The Ring |
| M14 | Hidden pick and a choice per ship | new | medium | Wrong Suspect |
| M15 | Claim race | extends the scavenger work | small | Supply Drops |
| M16 | Station hull share | new condition on the station attack | small | Last Stand Station |
| M17 | Later results | exists | none | most quests |
| M18 | Transform an item | extends `Becomes` | small | Framed |
| M19 | Item action that opens a page | extends item action handlers | small | The Thing in the Hulk |

### M1. Disabled, and the surrender

- **Rule.** A ship of a quest spawn is disabled when it has no working thruster, or no working reactor, for `DisabledSeconds` (5). Then its crew surrender: the vanilla AI surrender with its truce, the same as an accepted surrender (requirement 569), without the payout. A disabled ship stops firing. The objective line counts the parts: "Thrusters: 2 of 6 working."
- **Mark.** New. [code] The part kinds exist: `Tactics/DisableTargeting.cs` finds the weapon and thruster parts of a target (requirement 46). [assumed] The vanilla AI surrender can start from code for a ship that nobody asked; check the `Deals` path in `Diplomacy/Deals.cs`.
- **Fun.** Careful fire: the players aim at engines, not at the hull. A take-alive target plays differently from a kill.
- **Learn.** The offer says "engines out". The objective line counts working thrusters. A center message says "<ship> is dead in space. Its crew give up."
- **Risks.** Pillars: 2207 holds, since every ship can lose its thrusters; the surrender is the vanilla one. 2211: the line must count the parts, or the rule is silent. Lockstep: part health is sim state, read in the sim tick. Balance: the pay factor for "alive" (Rogue Ship Bounty: 3× against 2× for a wreck) must stay above the wreck pay, or nobody takes the hard way.

### M2. Bonus goal on an offer

- **Rule.** One offer in three carries one goal for +30 % money (section 5.2): Quiet, Fast, Whole or Kind. The mission's objectives decide which goals fit. The result line says "BONUS MET" or "BONUS LOST" with the reason.
- **Mark.** Extends the contract bonus (`Contracts/ContractBonusReward.cs`, requirement 102) [code].
- **Fun.** The same job plays another way.
- **Learn.** The goal shows under the contract terms on the offer, and the result line names it.
- **Risks.** Pillars: 2208 holds (a reward, not a fine); 2211 holds with the result line. Lockstep: the goal comes from the terms roll, which the mission ID seeds (requirement 100). Balance: 1 offer in 3 at +30 % adds about 10 % to mission money; check it with the economy model (finding 2).

### M3. Memory from a page or a mission end

- **Rule.** A page outcome or a mission result row records a memory of a named ship, with a new kind. Two new kinds: `Cured` (a rogue crew towed in alive) and `Betrayed` (a contact that the players chose against). Each kind gets one callback page (spec 72).
- **Mark.** Extends spec 72. [code] Today only a surrender, a pay-off, a bluff and a mayday record (`Memories.Record` in `Events/EventsArea.cs` and `Missions/MaydayObjective.cs`; `MemoryKind` in `Events/MemoryModel.cs`). Spec 77 has `Remember(kind)` as a page effect and a memory on mission rows (2623, 2629), not built.
- **Fun.** A choice comes back with a face.
- **Learn.** The callback page names the ship and the system.
- **Risks.** Pillars: 2210 holds through the cap of 4 callbacks per run and one per kind (requirement 2505). Each new kind takes one of the 4 slots when it fires; prefer a chain Arrival row when the return must happen. Lockstep: records run in sim logic. Balance: none.

### M4. Hold fire

- **Rule.** A condition that holds while no human ship and no hired ship fired within `radius` of a target ship or place, for a clock. A shot breaks it. The objective line shows a clock: "Hold fire: 1:42."
- **Mark.** Extends the duel's interference check: `Interferer` in `Friendly/Scientist.cs` finds a player or hired ship that fired within `PartnerInterferenceRange` (400) of the partner (requirement 493) [code]. Limit, kept: it does not know what the shot hit.
- **Fun.** Restraint under pressure: a target in range, and a reason not to shoot.
- **Learn.** The page names the rule; the objective line shows the clock; a chat line names the shot that broke it.
- **Risks.** Pillars: 2211 holds with the clock. A stray shot at another enemy near the target also breaks it; the radius must be small next to the fight (400 to 3,000). Lockstep: vanilla `LastWeaponFireTime` is sim state; the check runs in the sim tick. Balance: none.

### M5. Read by place

- **Rule.** An item action that works only where the holding ship is: in a sun's heat zone, in a nebula or an ion storm, or within a range of a station. Each place gives its own result, once. Out of place, the button is greyed out, and its tooltip names the place.
- **Mark.** Extends item action handlers (requirement 2350; `ItemActions.Handlers` in `Events/ItemActions.cs`) [code]. The place checks exist: `Worlds/HeatZone.cs`, `InNebula` in `Ai/CounterKiteStrategy.cs`, the storm check in `Ai/AiGate.cs` [code].
- **Fun.** The players go into hazards on purpose, in their own order.
- **Learn.** The greyed button and its tooltip.
- **Risks.** Pillars: 2205 holds (an item in the hold). Lockstep: the action is an MP input (requirement 1113). Balance: a read in a sun's zone costs hull; keep the read time at 8 s.

### M6. Scan a target

- **Rule.** A sensor array can scan a wreck or a named ship of a quest: the same button, range, progress bar and stop rules as the patrol listen (1,500, 8 s, combat stops it). The result is a fixed line from the quest and a run flag. No roll.
- **Mark.** Extends the patrol listen (requirements 1122, 1123) [code]. The listen picks a faction ship; the scan picks a quest target.
- **Fun.** A scout job: in co-op, one player scans while the other guards.
- **Learn.** The sensor array's button names the target; the line shows in the center and the chat.
- **Risks.** Pillars: 2206 holds (no gamble: a scan always works). Lockstep: an MP input and a sim tick, like the listen. Balance: none.

### M7. Named ship with readable traits

- **Rule.** A quest ship has a design with a built-in fact (weapon kind, an armored side) and, by the offer roll, a group report set at spawn (spec 67, for example "cloud use"). Scans reveal the facts; the prepared AI rules then act as for any prepared ship.
- **Mark.** Extends spec 67 (`Ai/AiLearn.cs`, `RunState.AiReports`) and spec 76 (designs) [code].
- **Fun.** Preparation pays.
- **Learn.** The scan lines of M6.
- **Risks.** Pillars: 2207: a report set at spawn is an exception to "enemies learn"; the spec of the quest names it. 2208: preparation is never required. Lockstep: the report is run state. Balance: one tier above the system (Hunter's Contract).

### M8. Closed door

- **Rule.** A quest outcome makes one station refuse the players for the rest of the run: it does not answer a hail, and crew cannot trade there, as in requirement 657. Its comms badge names the reason ("Dark: the Lattice").
- **Mark.** Extends station refusals (requirements 657 to 659) [spec].
- **Fun.** A choice leaves a mark on the map.
- **Learn.** The badge and the tooltip.
- **Risks.** Pillars: 2203: a refusal can take away the fuel floor of a station (finding 5). Rule: never the only trade station of a system, never the Buyer. 2211 holds with the badge. Lockstep: run state. Balance: one station only.

### M9. Loan ship

- **Rule.** A ship joins the chooser's fleet for `LoanMinutes` or until a flag (the effect `join`, requirement 1361). At the end, a page offers "Return it" (the effect `leave`) or "Keep it" (it stays; the owner's side turns hostile, and a raid comes one sector later). A broken condition (M4) ends the loan at once.
- **Mark.** Extends join (`Friendly/Join.cs`) and the debtor's timer (requirement 1368) [code].
- **Fun.** The players fly a ship above their tier.
- **Learn.** The ship label shows "LOANED 7:42", like the debtor's label.
- **Risks.** Pillars: 2209: "Keep it" must cost about the ship's worth: a raid one tier above and a hostile side. 2210: once per run (N4). Lockstep: run state and the sim tick. Balance: tier +1, never +2.

### M10. Eject an item from a contact

- **Rule.** An outcome takes the item from a contact ship's hold and pushes it out of the airlock as a loose crate beside it. The players tractor it in.
- **Mark.** Extends `DropNear` (requirements 1141, 1142) [code].
- **Fun.** The item crosses space; a fight can still take it.
- **Learn.** The result line says "The core floats over on a tether."
- **Risks.** Pillars: none. Lockstep: the outcome runs in the choice input. Balance: none.

### M11. Item heat per minute

- **Rule.** An item field: heat per minute while a player ship holds the item (stored or carried). A second field scales the time heat rate while the item is aboard (The Thing in the Hulk: × 0.5). The heat panel shows the extra rate and its cause.
- **Mark.** Extends the Tracer Beacon (requirement 1116, `Events.TracerHeatPerMinute` 3) [code].
- **Fun.** A clock that the players carry and can end at any time.
- **Learn.** A chat line each minute, as for the beacon; the item tooltip shows the rate.
- **Risks.** Pillars: 2230: a negative rate is a free heat cut; keep it to one item per run. Lockstep: the sim tick. Balance: N2.

### M12. Volatile item

- **Rule.** When the storage part that holds the item breaks, the item blows: each player ship within 300 loses `Blast` × max health on its 6 nearest parts. The Cold Hulk rule, for an item.
- **Mark.** Extends the hulk blast (requirement 1126) [code].
- **Fun.** The ship that carries it is the one to guard.
- **Learn.** The item tooltip; the offer text.
- **Risks.** Pillars: 2202: the vaults are left out of the blast, as in requirement 1126. Lockstep: no roll. Balance: 0.3 is the Derelict Survey Ship blast.

### M13. Duel step

- **Rule.** A step: one fighter against one champion ship. The fighter attacks only the champion (`HunterOrders.Overrides`). Interference (M4 with 400) ends the duel as a forfeit. The fighter yields below a health share (requirement 494). The champion can yield with an order after 30 s.
- **Mark.** Extends the scientist duel (requirements 491 to 494, `Friendly/Scientist.cs`) [code].
- **Fun.** A clean fight with rules.
- **Learn.** The page names the rules; the objective line shows "Duel: <fighter>. No help."
- **Risks.** Pillars: 2207 holds (both ships follow the same rules). Lockstep: orders are MP inputs (spec 77, Orders). Balance: the purse (The Ring).

### M14. Hidden pick and a choice per ship

- **Rule.** The offer roll picks one ship of a spawn group as the target and keeps it hidden. A page can list one choice per ship of a group, with the ship's name.
- **Mark.** New. Spec 77 has `Value<T>` (2634) and a `Ship(spawn)` token, but no pick of one ship and no choices from a list.
- **Fun.** The players choose the target, and can be wrong.
- **Learn.** The page lists the names; the result comes later (news).
- **Risks.** Pillars: 2206: the accusation is a clear deal; the risk sits in the players' judgment, which the scans feed. 2211: a wrong pick looks like a success at first; the later news must name it. Lockstep: the pick uses the offer's stream (2626). Balance: N1.

### M15. Claim race

- **Rule.** A role for rival ships: fly to a container and salvage it at once, without the cooldown of requirement 1331. A rival that dies drops what it took.
- **Mark.** Extends the scavenger work (`Scavenger.FindTarget`, `Scavenger.Work`, requirement 1337) [spec].
- **Fun.** A race in the open.
- **Learn.** A chat line: "Two crews already race for the pod."
- **Risks.** Pillars: 2207 holds. Lockstep: the AI tick. Balance: the pod value (Supply Drops).

### M16. Station hull share

- **Rule.** A condition on a station under attack: its hull share below a value. It opens the evacuation page.
- **Mark.** New condition on the station attack (spec 90 to 98, `Events/StationAttackModel.cs`) [code].
- **Fun.** The players build bunks under fire.
- **Learn.** The page counts the free bunks.
- **Risks.** Pillars: none. Lockstep: part health in the sim tick. Balance: 0.3 money units per evacuee.

### M17. Later results

- **Rule.** Four ways bring a result back later. Pick the cheapest that fits:
  1. An Arrival event with a flag of an age (`Need { FlagAges }`) [code]. Run-wide, rules only. It competes with the normal Arrival roll.
  2. A chain Arrival stage (`AfterSectors`, requirement 165) [spec]. Tied to the chain's station.
  3. A callback (requirement 2503) [code]. Rare: 4 per run, each kind once (requirement 2505).
  4. News after a delay (`NewsDelaySeconds`, spec 2703, `Settle/SettleModel.cs`) [code]; spec 77 names it `Outcomes.Later`.
- **Mark.** Exists.

### M18. Transform an item

- **Rule.** An outcome turns every unit of one item in the fleet into another item, in the same slot (the dossier becomes evidence).
- **Mark.** Extends `Becomes` of item actions (requirement 1112) [code], as an outcome.
- **Risks.** Lockstep: the outcome runs in the sim tick or the choice input. None else.

### M19. Item action that opens a page

- **Rule.** An item action handler opens a page in the event window, with the page gate of requirement 474.
- **Mark.** Extends item action handlers (requirement 2350) [code]. Spec 77 has a beat on an item action (`ItemAction(item, action)`, 2650).
- **Risks.** Pillars: 2206: the page is a clear deal; the gamble stays in the world. Lockstep: an MP input.

### 6.1 Reuse map: what exists, what is missing

Marks: [code] checked in code on `main` at `c5fde9e1`; [spec] read in the spec only; [assumed] not checked; [PR] in an open PR.

| Quest | Exists | Missing | Build |
|---|---|---|---|
| The Buyback | hand-over with a page (`Events/HandOverObjective.cs`) [code]; item action contents (requirement 1115) [code]; Tracer Beacon (1116) [code]; `ContactTurns` (1118) [code]; `SourceShipTag` (1107) [code]; chain Arrival stages (165) [code]; `apprentice` (1362) [code] | M10, M11, 2 items | small |
| Clean Work | `HotCargoContractBonus` (102) [code]; terms (100) [spec] | M2 | small to medium |
| Rogue Ship Bounty | `Tactics/DisableTargeting.cs` [code]; `AllocUniquePlayerIndex` [code]; the tug (2352) [code]; `Trader` spawn [code] | M1, M3 (`Cured`) | small |
| The Benefactor | `Need { MinHeat; MinSectorsLeft; FlagAges }`, `Cost { Tech }` [code]; `Spawn` of a mission [code] | M4 | small |
| The Missing Family | chain stages, recovery, bunks [code]; `Worlds/FindLairObjective.cs` [code] | the yacht design; P16 for the link | content only |
| Hunter's Contract | spec 67 reports and the cloud hold [code]; the listen (1122) [code]; Hunter Recorder (2355) [code] | M6, M7, 3 designs | small |
| Two Handlers | `hc_courier` [code]; `ContactTurns` [code]; `CustomsCutter` spawn [code] | M1, M10, M3 (`Betrayed`) | small |
| The Vault Job | `Pursuit/Outage.cs` [code]; `ChainDepot` [code]; the tow [code]; goods hand-over (2384) [code] | M4, M9, an outage effect, the role page | new system |
| Framed | `HunterOrders.Overrides` [code]; Close the Pass runners [code]; hand-over at a station [code] | M1, M11, M18, a relay place | small |
| The Thing in the Hulk | signal wreck kinds (2353) [code]; `FlagAges` [code]; station attack [code] | M8, M11 (factor), M19 | small |
| Wrong Suspect | the listen [code]; `AllocUniquePlayerIndex` [code]; news (2703) [code] | M6, M14 | small, one new rule |
| The Ring | the duel, interference, yield (491 to 494) [code]; option rows (590) [spec] | M13 | small |
| Runaway Drones | Computer ships (spec 45) [spec]; join [code]; the tug [code]; the search circle [code] | the drone design, the Hider role, M1 | small |
| The Recorder Layers | handlers (2350) [code]; place checks [code] | M5; the cache ship [PR] #440 | small |
| Supply Drops | the scavenger work (1337) [spec]; stage responses (190) [spec] | M15, the pod design; `SpawnLoot` [PR] #440 | small |
| Too Good a Fence | thieves (spec 63) [code]; `hc_thief_<tier>` [code]; Off the Books pages [code] | a trap trigger at a range | content only |
| The Puppet | the listen [code]; escorts (spec 64) [code] | M6 | small |
| The Borrowed Gunship | join [code]; `leave` [code]; `ChainDepot` [code] | M4, M9 | small |
| Hot Potato | Tracer Beacon [code]; hulk blast (1126) [code] | M11, M12 | small |
| Smuggler's Ledger | item actions, hail lines with an item need [code] | a handler that names the stations | small |
| Last Stand Station | station attack (spec 90 to 98) [code]; bunks, `CrewLeaves` [code] | M16 | small |

### 6.2 Overlaps with other docs and specs

| Doc or spec | Overlap | What a quest must do |
|---|---|---|
| `docs/mission-fidelity.md` ([#423](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/423) "docs(mission-fidelity): status of each gap from the code; expand the open gaps") | The rule: what the text says you carry is a real item; what it says you give, scan or meet is a real action. Its gap 14 proposes a Hunter Recorder item. | Every quest item is a resource (requirement 1100). The Hunter Recorder of gap 14 can serve Hunter's Contract and The Missing Family too. |
| Chains (spec 25, CHAINS.md) | One chain per station (160), the first stage is a station mission (162), Arrival stages (165). | A quest with stages in later systems is a chain. Its first stage is a mission at a station. |
| Callbacks (spec 72) | 4 per run, each memory kind once (2505). | A new kind (`Betrayed`, `Cured`) takes one of the 4 slots when it fires. Prefer flags with ages (M3, M17). |
| Mission items and hand-overs (spec 52) | Item on accept, page cost, lost check, recover from a ship. | The Buyback, Two Handlers and the Benefactor's first ask are hand-overs. |
| Events (spec 22, 40) | Arrival events with flags; every ship in a story hails with its page (2420). | A quest's NPC is a ship that hails, never a popup. |
| Escorts (spec 64) | The meeting, the alone clock, raiders that want the escort. | The Vault Job's tug and any "bring them home" step use escorts. Nothing flies back to a system behind (2557). |
| Friendly encounters (spec 54) | `join`, `apprentice`, `debtor`: a ship joins or follows for a time. | The pirates who help once (The Buyback) and The Borrowed Gunship use these effects. |
| Run map (spec 74) | Systems behind close (2557). A closed system ahead stays reachable, but keeps all heat and hunters wait (2559, 2560). Pay left behind is lost (2567). | A quest target ahead is a route choice. A quest never needs a way back. |
| The Operation ([#398](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/398) "docs: brainstorm The Operation, a corporate Director per run") | Favors: a bill that comes due. | The Benefactor now uses run flags with ages (5.4). A shared favor block is still possible when The Operation needs one. The Mole lives there. |
| Big event pacer (spec 905, 906) | Callbacks, maydays, outages and others share one pacer. | A quest event that is "big" asks the pacer, so two big things do not land at once. |
| Mission content in C# (spec 77; [#436](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/436) "feat(content): mission content in C#, batch 1: runtime and the Rumoured Stash", [#442](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/442) "feat(content): mission content in C#, batch 3: every event page and chain is content") | Every quest is content: steps, triggers, outcomes, roles. | Each design names its spec 77 terms; section 11 lists what is missing. Build quests as content after batch 3 (section 7). |
| Mod ship designs (spec 76) | Content names `hc_` designs like vanilla ships (requirements 2600 to 2606). | New designs: `hc_yacht`, three raiders, `hc_cargo_drone`, `hc_supply_pod`. Each passes the ship editor checks (`Core/ShipCheck.cs`). |
| Missions left behind (spec 78, [#434](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/434) "feat(settle): missions left behind end, bring news and late pay; the stash pays at the site") | A mission behind the line ends; news, late pay. | A quest stage left behind follows spec 78; a chain row for `abandoned` overrides it. News is a later result (M17). |
| The cache ship ([#440](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/440) "feat(stash): a found stash is a cache ship with real cargo; the mission pays fame only") | Loot as a real container, sized by value. | The Recorder Layers and Supply Drops use it; The Vault Job's container too. |
| Claim Jumpers and the mission markers ([#431](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/431) "fix(missions): Claim Jumpers mines and guards ore; every mission shows on the map; leave early asks first") | Every mission in progress shows a ring on the map. | Quest steps get their map ring for free; no quest needs its own marker rule. |
| Escort pacing ([#435](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/435) "fix(missions): escorts keep pace with the players and wait sooner; ambush raiders spawn live; Close the Pass gives time to kill the convoy") | Escorts, ambush raiders, Close the Pass runners. | The Vault Job's Tug and The Puppet's escort use the escort rules of that PR. Cold Run is dropped in its favor. |

## 7. Suggested order

Build each shared mechanic with its first quest. Write the quests as spec 77 content once batch 3 ([#442](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/442) "feat(content): mission content in C#, batch 3: every event page and chain is content") is on `main`. A quest in rules before that is work that the migration does twice.

1. **Rogue Ship Bounty** with M1 (disabled) and M3 (`Cured`). Then **Two Handlers** with M10; it reuses M1 and M3.
2. **The Buyback**: M10 exists by then; add M11.
3. **The Benefactor** with M4 (hold fire). Then **The Borrowed Gunship** (M4, and M9) and **The Ring** (M13 grows from the same duel code).
4. Cheap fillers, any time: **Too Good a Fence** (content only) and **Hot Potato** (M11 exists by then; add M12).
5. **The Missing Family** (content only) and **Clean Work** (M2).
6. M6 (scan): **Hunter's Contract**, then **Wrong Suspect** (with M14).
7. **Framed** and **The Thing in the Hulk**.
8. **The Vault Job** last, when M4 and M9 exist.

## 8. Open questions

Questions 1 to 12 come from the first version; none has an answer yet. Questions 13 to 20 are new.

1. **Order.** Start with Rogue Ship Bounty, Two Handlers and The Buyback (section 7)? Or is a story quest first more important to you?
2. **Clean Work.** A bonus on about 1 offer in 3, at +30 % money: right, or too much noise?
3. **Callbacks or Arrival stages.** Quest results come back as chain Arrival stages, so they do not use the 4 callback slots. Two quests add a callback kind (`Cured`, `Betrayed`). OK?
4. **The Benefactor's price.** A refused ask takes a tech stack. Too harsh, or right for a deal that took heat from 90 to 20?
5. **Too Good a Fence.** Now a thief trap with tells (the AI cannot cut ships, requirement 2470). Keep it?
6. **The Vault Job.** Worth its cost as the co-op showpiece, with The Double Cross inside it?
7. **Names.** Resolved by the merge: the earlier idea "Ghost Signal" goes into The Thing in the Hulk; the event keeps its name.
8. **The Benefactor and clear deals.** Name the price shape on the page ("three favors; a refusal costs a crate"), as section 5.4 proposes?
9. **The Missing Family's return.** Is "hand them to his courier in that system" a fair stand-in for "bring them back"?
10. **Clean Work's size.** Keep +30 %, which changes how players fly, or go lower?
11. **Memory from a page.** Add the two kinds `Cured` and `Betrayed`? Each takes a callback slot when it fires.
12. **Quest length.** Keep every quest to one stage per system?
13. **Clean is out.** Vanilla does not record who made a wreck (section 5.2). Drop the goal Clean, or use "no ship of the mission's own spawns becomes a wreck"?
14. **Disabled means surrender.** A ship with no working thruster (or reactor) gives up and stops firing (M1). Or should it keep its turrets, and the tug must come under fire?
15. **Loan ships.** The Borrowed Gunship can be kept: a ship one tier above, for a raid and a hostile side. Allow "Keep it" at all?
16. **A heat cut that the players carry.** The Lattice Core halves the time heat while aboard, for 2 sectors (about 24 heat). It is free, like the Hunter Recorder (requirement 2355). OK, or does it need a price now?
17. **Hot Potato.** +1.5 heat a minute for 8× std money one sector later. Right scale?
18. **A kept drone.** Runaway Drones gives a free crewless ship with a Computer. Too strong a reward?
19. **Drops.** Drop The Puppet and Smuggler's Ledger? Both are weak (section 4).
20. **Content first.** Build new quests only as spec 77 content, after batch 3 (section 7)? It delays the first quest until #442 is on `main`.

## 9. Claims not verified

- Source pages were read through web search results and the guide pages that they name. Fandom wiki pages refused a direct fetch (HTTP 402), so the Fandom links come from search results.
- "Count Reuven's Treasure" as the source of The Double Cross: checked, and wrong; see 4.1.
- "The Heist": the details come from fan guides (Lore Fortress), not from CD Projekt Red.
- The Borrowed Gunship: that the Basilisk is lent for one fight, and that Panam leaves when V starts early, is not checked.
- Fists of Fury: the details of the fights were not read; only the quest names.
- Rogue Ship Bounty: the size of the source's extra reward differs between sources.
- Vanilla records who made a wreck: checked [code]. It does not: `CareerSimModeManager.OnShipJunked` gets only the ship and its old side. So the goal Clean is out (5.2).
- A disabled ship can get the vanilla AI surrender from code without a demand (M1): [assumed]. Check the `Diplomacy/Deals.cs` path.
- The new designs (`hc_yacht`, the three raiders, `hc_cargo_drone`, `hc_supply_pod`) do not exist. Each must pass the ship editor checks.
- Spec 77 terms (`Steps`, `Roles`, `Remember`, `Later`, `SpawnLoot`) are plans in open PRs (#436, #440, #442), not code on `main`.
- A ship with an allegiance of its own fights pirates and traders (needed for Rogue Ship Bounty): [assumed]. The call exists (`AllocUniquePlayerIndex`, used by `ContactReaction.Hostile`) [code]; that the new side is an enemy of pirates and traders is not checked.
- Telemetry `gs` is run game seconds: [assumed] from TELEMETRY.md field names; the sector times in 2.5 use it.

## 10. Sources

The Witcher 3: [Wikipedia, Hearts of Stone](https://en.wikipedia.org/wiki/The_Witcher_3:_Wild_Hunt_%E2%80%93_Hearts_of_Stone); [PC Gamer, Family Matters](https://www.pcgamer.com/the-witcher-3-family-matters-best-ending-choices/); [Game Rant, The Whispering Hillock](https://gamerant.com/witcher-3-should-you-save-or-kill-tree-spirit-whispering-hillock/); [TheGamer, Open Sesame](https://www.thegamer.com/the-witcher-3-open-sesame-quest-guide/); [xgamerss, Open Sesame](https://xgamerss.com/article/witcher-3-open-sesame/); [Fextralife, Carnal Sins](https://thewitcher3.wiki.fextralife.com/Carnal_Sins); [Fextralife, Count Reuven's Treasure](https://thewitcher3.wiki.fextralife.com/Count_Reuven's_Treasure); [Prima Games, contracts](https://primagames.com/news/witcher-3-wild-hunt-contracts-guide-kill-monsters).

Cyberpunk 2077: [Fextralife, The Pickup](https://cyberpunk2077.wiki.fextralife.com/The_Pickup); [TheGamer, The Pickup](https://www.thegamer.com/cyberpunk-2077-the-pickup-all-branches-choices/); [Fextralife, Breaking News](https://cyberpunk2077.wiki.fextralife.com/Breaking_News); [PowerPyx, Psycho Killer](https://www.powerpyx.com/cyberpunk-2077-psycho-killer-walkthrough/); [GamesRadar, Delamain](https://www.gamesradar.com/cyberpunk-2077-delamain-epistrophy-core-choice-decision-reward-what-do-you-get/); [Dot Esports, The Hunt](https://dotesports.com/cyberpunk/news/cyberpunk-2077-how-to-complete-the-hunt-quest); [Fextralife, Sweet Dreams](https://cyberpunk2077.wiki.fextralife.com/Sweet_Dreams); [Kotaku, Dream On](https://kotaku.com/cyberpunk-2077-peralez-quest-jefferson-dream-on-choice-1849787559); [PC Gamer, Songbird or Reed](https://www.pcgamer.com/cyberpunk-2077-phantom-liberty-songbird-reed-choice/); [PC Gamer, airdrops](https://www.pcgamer.com/cyberpunk-2077-phantom-liberty-airdrops-rewards/); [PC Gamer, Panam](https://www.pcgamer.com/cyberpunk-2077-panam-palmer-romance-riders-on-the-storm/); [game8, Beat on the Brat](https://game8.co/games/Cyberpunk-2077/archives/Quests-Beat-on-the-Brat); [Lore Fortress, The Heist](https://www.lorefortress.com/cyberpunk/cyberpunk-2077-story-explained).

## 11. Primitives for the content system beyond spec 77

This list goes to the "Hot Cargo: missions DSL" thread. Each primitive is one that a quest above needs and that spec 77 (in [#436](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/436) "feat(content): mission content in C#, batch 1: runtime and the Rumoured Stash") does not have. The draft [#429](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/429) "docs(spec): design draft of mission content in C#" is closed; its spec lives in #436. Names follow the style of spec 77 (2614): factories in plural classes, typed handles.

| # | Primitive | Kind | What it does | Mechanic | Quests | Nearest in spec 77 |
|---|---|---|---|---|---|---|
| P1 | `ShipState.Disabled`, `Steps.Disable(spawn, seconds)` | condition, step shortcut | a ship with no working thruster or no working reactor for N s; it surrenders | M1 | Rogue Ship Bounty, Two Handlers, Framed, Runaway Drones | ship states (2631); `Steps.Take` (2632) |
| P2 | `Mission.Bonus(goal, payFactor)` and the goals `Quiet`, `Fast`, `Whole`, `Kind` | mission field, conditions | an optional goal that adds pay and a result line | M2 | Clean Work | `Pay`, `ScalePay` (2623) |
| P3 | `MemoryKind.Cured`, `MemoryKind.Betrayed` | enum values | new memory kinds for `Remember(kind)` | M3 | Rogue Ship Bounty, Two Handlers | `Remember(kind)` (2623, 2629) |
| P4 | `HeldFire(target, radius)` | condition | no player or hired ship fired within radius of the target; usable in `Clock.While` and `FailIf` | M4 | The Benefactor, The Borrowed Gunship, The Vault Job, The Ring | `Clock.While` (2634) |
| P5 | `Item.Action(name).At(PlaceKind, outcomes)` with `PlaceKind.HeatZone`, `Nebula`, `IonStorm`, `NearStation(range)` | item definition | an item action that works only in a kind of place, once each | M5 | The Recorder Layers | `Beat.ItemAction` (2650) |
| P6 | `Steps.Scan(target, seconds, range)` | step shortcut | a sensor array action on a wreck or ship of the mission; a fixed result line and a flag | M6 | Hunter's Contract, Wrong Suspect, The Puppet | `Steps.Stay` with `needs` (2632) |
| P7 | `Spawns.Ships(...).Prepared(Habit...)` | spawn option | a group report of spec 67 set at spawn | M7 | Hunter's Contract | spawn options (2624) |
| P8 | `Outcomes.Refuse(station, why)` | outcome | one station refuses the players for the rest of the run, with a badge | M8 | The Thing in the Hulk | none |
| P9 | `Effects.Lend(spawn, minutes)`, `Effects.Return` | effects | a ship joins the fleet for a time, then leaves; keep is a page choice | M9 | The Borrowed Gunship, The Vault Job | `Effects.Join`, `Effects.Leave` (2623) |
| P10 | `Outcomes.Eject(item, from: spawn)` | outcome | the item leaves a ship's hold as a loose crate beside it | M10 | The Buyback, Two Handlers | `DropNear`; `SpawnLoot` (2678) |
| P11 | `Item.HeatPerMinute(selector)`, `Item.TimeHeatFactor(selector)`, `Item.Blast(share)` | item fields | heat while held; a scaled time heat rate while held; a blast when its storage breaks | M11, M12 | The Buyback, Framed, Hot Potato, The Thing in the Hulk | `Item` handle (2612) |
| P12 | `Outcomes.Transform(item, into)` | outcome | every unit of an item in the fleet becomes another item | M18 | Framed | item `Forms` (2631) |
| P13 | `Roll.Pick(spawn)` into a `Value<ShipRef>`, and `Choices.ForEach(spawn, ...)` | roll, page builder | pick one ship of a group in secret; a page choice per ship, with its name | M14 | Wrong Suspect | `Value<T>` (2634), `Token.Ship` (2618) |
| P14 | `Roles.Claimant(container)`, `Roles.Hider(place, wakeRadius)` | roles | rivals that salvage a container at once; a ship that holds still until a player ship is near | M15 | Supply Drops, Runaway Drones | `Roles.Runner`, `Roles.Raider` (2639) |
| P15 | `Steps.Duel(spawn, champion, interference)` with the order `Yield` | step shortcut, order | one ship against one champion, with the forfeit and both yields | M13 | The Ring (and the scientist duel) | orders (2637) |
| P16 | `Row.IfFlag(Flag)` on chain and mission rows | row condition | a row that reads a run flag, so one story's choice changes another story's ending | M17 | The Missing Family and The Thing in the Hulk | chain flag conditions (2628) |
| P17 | `Places.Relay` (the nearest gate, or the one toward a place), `Places.Nebula`, `Places.Asteroids` | places | computed places for runners, hiders and readers | — | Framed, Runaway Drones, Hunter's Contract | `Places.NearestStation` (2633) |
| P18 | `Station.HullShare(station) < x` | condition | a station under attack below a hull share | M16 | Last Stand Station | ship conditions (2631) |
| P19 | `Effects.Outage(seconds)` | effect that the Pursuit area registers | a relay outage from content | — | The Vault Job | effects registry (2623) |
| P20 | `Spawns.Ships(...).OwnSide()` | spawn option | a ship with its own hostile side, enemy of all (`AllocUniquePlayerIndex`) | — | Rogue Ship Bounty, Framed | allegiance in `Spawns.Ships` (2624) |

Not needed beyond spec 77, checked: delayed results (`Later`, flags with ages, Arrival stages), page carriers and hail pages, hand-overs with item forms, cache containers (`SpawnLoot`), the escort roles, the run-level beats, bunks and crew effects, tug tows (`Roles.Towed`). Each quest in section 4 and 5 uses them as spec 77 names them.
