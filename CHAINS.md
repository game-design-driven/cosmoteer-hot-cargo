# Hot Cargo chains

Story chains: missions in parts, one chain per station. Spec requirements 160 to 175 (`spec/25-chains.md`) describe the system. This file holds the design and the catalog.

The content is the source of truth: each chain is a C# story file in `mod/content/Chains` (spec 77) with its stages, result rows and pages; its stage missions are content missions with `Offers.Stage` in `mod/content/Chains/StageMissions.cs`. The catalog graphs and stage missions table below are generated (`python3 tools/gen-catalog-docs.py`).

## 1. Goals

- A station has a story. You come back to it, and it remembers what you did.
- Every stage ends in a result that matters: success, a failure kind, or a choice. The next stage depends on that result.
- Consequences show up later: a station that sends collectors, a rival who returns, a standing price, a defector's friends.
- Stages use Cosmoteer mechanics: escort, careful targeting, mining, salvage hauling, guarded wrecks, depots, ambushes.
- Chains use the Hot Cargo world: fences, the corporation, rival thieves, desperate stations, defectors and corrupt officers.

## 2. How chains work

### Assignment

- When the players first enter a system, each trade or military station of a faction gets one chain (chance `Chains.StationChance`, default 0.6), until `Chains.MaxNewChainsPerSystem` (default 2) stations of the system have one. In sector 1 the station nearest to the fleet always gets one first, so the first station of a run offers a story chain. The Buyer and hostile stations get none, and no chain starts in the Buyer's system (spec S25-1).
- The pick is weighted (`Weight` in the chain content) among chains whose `MinSector`, `MaxSector` and `Stations` fit. Only the chains that the run used least often take part, so no chain repeats while an unused one fits.
- The first stage of every chain is a mission offer in the station's comms. The players choose to start the chain.

### Stages

| Kind | Where | Starts |
|---|---|---|
| Mission | Station | The offer shows in the station's comms, in the "Story Chains" category. A declined or expired offer comes back on the next visit. Its ships stay neutral until the players accept it. |
| Mission | Return, Arrival | The mission goes straight into the mission log, near the station or the fleet. The event window shows the stage title and briefing. |
| Page | Station | The choice window opens when a player ship comes within `PageTriggerDistance` (1,500) of the station. |
| Page | Return, Arrival | The choice window opens `LaterDelaySeconds` (8 s) after the system switch. |

- **Return**: the next time the players enter the station's system, after they left it. No chain uses it: on the run map the players do not come back (spec 2557).
- **Arrival**: the first arrival in a new system, `AfterSectors` sectors after the stage began. `AfterSectors = 0` starts the stage in the current system, 8 s after it began.

### Results

- A mission stage gives `success`, `timeout` (a time limit ran out), `lost` (a protected ship died), `abandoned` (the players abandoned it in the log) or `fail` (any other failure).
- A page gives the `ChainResult` of the outcome that the players got. A page outcome can also lead to a follow-up page.
- The stage's result rows handle the result: the first row whose `On` matches and whose chain flags hold wins. `timeout`, `lost` and `abandoned` fall back to `fail`. Every result falls back to `any`.
- A row applies its consequences, adds its story line, and moves to `Next`. An empty `Next` ends the chain.

### Consequences

| Consequence | How |
|---|---|
| Money, money in tech value, fame, heat, tech, crew, resources, hull damage, spawned ships, event flags | `Effects` on a row, or the outcome of a page. Same units as events (EVENTS.md section 2). Gains split between the players. A loss comes from the player who chose, or from the richest player for a mission result. |
| Reputation with the station's faction | `Reputation` on a row, in standard mission reputation at the sector tier. Vanilla prices and police follow reputation. |
| Open or close branches | Chain flags: `SetFlags` and `ClearFlags` on a row, `IfFlags` and `NotFlags` on later rows of the same chain. |
| Change what later stages spawn | The graph: each result leads to its own stage, with its own mission. |
| Later consequences | Return and Arrival stages: collectors at the station, inspectors, a rival fleet, a hit squad. |
| A better price at the station | A page stage that leads back to itself: a standing offer that opens on every visit. |
| Effects on random events | Event flags, for example `fake_codes` for the Corporate Checkpoint event. |

### Presentation

- Comms: a chain stage offer is named "[Chain] <chain title>: <stage title>" with "[Chain]" in gold. Its description is the stage brief: what to do, then the catch. Its reward list has a gold "Story chain, part N" line; its tooltip shows "So far:" and the last story lines.
- The comms mission list and the mission log group chain stages in their own category, "Story Chains".
- Chain pages and results use the event window. A result that leads to a page at the station shows above that page, so the window goes straight on. An unanswered ship hail does not hold them back (spec S22-1).

## 3. Catalog

Graph legend: rectangles are missions, rounded boxes are pages, edges are results, `END` ends the chain.

<!-- BEGIN GENERATED: chains-catalog — tools/gen-catalog-docs.py (do not edit by hand) -->
### Lights Out (`lights_out`)

Stations: trade stations; terms: free, trail 0.5. Source: `mod/content/Chains/LightsOut.cs`.

```mermaid
graph LR
  ore["Reactor Shielding (Mine)"]
  thanks("Brandt's Thanks")
  dark("Dark Station")
  inspection["Arrival +1: Corporate Inspection (StationRaid)"]
  ore -->|"success"| thanks
  ore -->|"fail"| dark
  thanks -->|"hide: heat -20"| inspection
  thanks -->|"crew: crew +2"| END1[END]
  dark -->|"refugees: fame +0.3, heat +10, crew +2"| END2[END]
  dark -->|"coil: cost coil, 0.6 money, rep +1"| END3[END]
  dark -->|"leave: rep -1"| END4[END]
  inspection -->|"success: rep +2"| END5[END]
  inspection -->|"fail: heat +10, rep -1"| END6[END]
```

### The Black Box (`black_box`)

Stations: any station; terms: fee 0.2, heat +5, informant 10%. Source: `mod/content/Chains/BlackBox.cs`.

```mermaid
graph LR
  recorder["The Black Box (BlackBox)"]
  playback("Playback")
  routes("Arrival +1: Courier Schedule")
  courier["Arrival +0: Courier Run (CourierHit)"]
  sting["Arrival +1: The Sting (Ambush)"]
  recorder -->|"success"| playback
  recorder -->|"fail"| END1[END]
  playback -->|"sold: 2.5 money"| END2[END]
  playback -->|"routes: heat -15"| routes
  playback -->|"deal: heat -30"| END3[END]
  playback -->|"trap"| sting
  routes -->|"hit"| courier
  routes -->|"slip: heat -15"| END4[END]
  courier -->|"success: tech +1"| END5[END]
  courier -->|"lost: heat +5"| END6[END]
  courier -->|"fail"| END7[END]
  sting -->|"success: fame +0.3"| END8[END]
  sting -->|"fail: heat +15"| END9[END]
```

### The Commander's Price (`commanders_price`)

Stations: military stations; terms: free, heat +4, informant 5%. Source: `mod/content/Chains/CommandersPrice.cs`.

```mermaid
graph LR
  patrol["Clear the Lane (ClearRaiders)"]
  offer("The Commander's Price")
  convoy["Navy Tender (Escort)"]
  reported["Arrival +1: Hale's Report (StationRaid)"]
  patrol -->|"success"| offer
  patrol -->|"fail: rep -0.5"| END1[END]
  offer -->|"bribe: cost 1 money, heat -25"| END2[END]
  offer -->|"job"| convoy
  offer -->|"refuse: rep -1"| reported
  convoy -->|"success: heat -30, rep +1"| END3[END]
  convoy -->|"lost: heat +15, rep -1.5"| END4[END]
  convoy -->|"fail: heat +10, rep -1"| END5[END]
  reported -->|"success: fame +0.3"| END6[END]
  reported -->|"fail: heat +10"| END7[END]
```

### The Fence's Ledger (`fence_ledger`)

Stations: trade stations; terms: free, heat +3, informant 5%. Source: `mod/content/Chains/FenceLedger.cs`.

```mermaid
graph LR
  courier["Quiet Freight (Escort)"]
  offer("Mara's Offer")
  standing("Mara's Account")
  debt("Mara's Bill")
  collectors["Arrival +1: Debt Collectors (StationRaid)"]
  courier -->|"success"| offer
  courier -->|"lost: heat +5"| debt
  courier -->|"fail"| debt
  offer -->|"account"| standing
  offer -->|"codes: heat -10, set `fake_codes`"| END1[END]
  offer -->|"paid: 0.8 money"| END2[END]
  standing -->|"sold: cost 1 tech, 1.33× tech value, heat -5, cost 2 tech, 2.66× tech value, heat -10"| standing
  standing -->|"later"| standing
  standing -->|"closed"| END3[END]
  debt -->|"pay: cost 1 money"| END4[END]
  debt -->|"crate: cost 1 tech, 0.2 money"| END5[END]
  debt -->|"refuse: rep -1"| collectors
  collectors -->|"success: fame +0.3"| END6[END]
  collectors -->|"fail: heat +10"| END7[END]
```

### The Magpies' Rivalry (`magpie_rivalry`)

Stations: any station; terms: heat +2, rival `magpies`. Source: `mod/content/Chains/MagpieRivalry.cs`.

```mermaid
graph LR
  race["Salvage Race (SalvageRace)"]
  parley("Parley")
  gloat("Rook's Offer")
  favor("Arrival +1: Rook Calls In")
  ambush["Arrival +0: Take It Back (Ambush)"]
  race -->|"success"| parley
  race -->|"fail"| gloat
  parley -->|"truce"| favor
  parley -->|"warn: fame +0.3"| END1[END]
  gloat -->|"buy: cost 0.5 money, processor"| END2[END]
  gloat -->|"fight"| ambush
  favor -->|"even: heat -15"| END3[END]
  favor -->|"partners: cost 0.3 money, heat -30"| END4[END]
  ambush -->|"success: fame +0.3, processor"| END5[END]
  ambush -->|"fail"| END6[END]
```

### The Quiet Defector (`quiet_defector`)

Stations: any station; terms: fee 0.3, heat +8, trail 1.5, informant 10%. Source: `mod/content/Chains/QuietDefector.cs`.

```mermaid
graph LR
  extract["Extraction (Extraction)"]
  debrief("Debrief")
  insider("Arrival +1: Old Schedules")
  depot["Arrival +0: Okafor's Depot (Depot)"]
  vengeance["Arrival +1: Okafor's Friends (Ambush)"]
  extract -->|"success"| debrief
  extract -->|"lost: heat +10, rep -0.5"| END1[END]
  extract -->|"timeout: heat +15"| END2[END]
  extract -->|"fail"| END3[END]
  debrief -->|"aboard: heat -10"| insider
  debrief -->|"navy: 0.5 money, rep +1.5"| END4[END]
  debrief -->|"sold: 1.5 money, heat -20"| vengeance
  insider -->|"raid"| depot
  insider -->|"slip: heat -25"| END5[END]
  depot -->|"success: tech +1"| END6[END]
  depot -->|"fail"| END7[END]
  vengeance -->|"success: fame +0.3"| END8[END]
  vengeance -->|"fail: heat +10"| END9[END]
```
<!-- END GENERATED: chains-catalog -->

## 4. Stage missions

<!-- BEGIN GENERATED: chains-stage-missions — tools/gen-catalog-docs.py (do not edit by hand) -->
| Mission (`StageMissions`) | ID | Pay | Notes |
|---|---|---|---|
| `Escort` | `chain_escort` | 2× money, 2× fame, 1× rep | Escort {value} to the jump point. Raiders wait on the way. |
| `Extraction` | `chain_extraction` | 2× money, 2× fame, 1× rep | Destroy the escorts of {value} and keep the transport whole. Then get Okafor off it. |
| `CourierHit` | `chain_courier_hit` | 1× money, 1× fame | Destroy the escorts of {value} and keep the transport whole. |
| `Mine` | `chain_mine` | 2× money, 2× fame, 1× rep | Bring iron to the station before the time runs out. |
| `SalvageRace` | `chain_salvage_race` | 2× money, 2× fame, 1× rep | Haul the processors of the cargo pod to the station before the rival crew gets them. |
| `ClearRaiders` | `chain_clear_raiders` | 2× money, 2× fame, 1× rep | Destroy the raiders near the station. |
| `BlackBox` | `chain_black_box` | 2× money, 2× fame, 1× rep | Destroy the drone that guards the wreck. Recover the flight recorder and hand it to the broker at the station. |
| `StationRaid` | `chain_station_raid` | 1× money, 1× fame | Corporate ships came for the vault. Destroy them. |
| `Ambush` | `chain_ambush` | 1× money, 1× fame | A corporate ship dropped in to take the vault. Destroy it. |
| `Depot` | `chain_depot` | 1× money, 1× fame | Destroy the corporate supply depot: its defense platforms and its guard. |
<!-- END GENERATED: chains-stage-missions -->

Contract terms (spec 164): each Station stage has `Terms` (a `HotCargoContract`), so the same mission can cost differently in two chains. Return and Arrival missions carry zero terms.

## 5. Content rules for authors

- Start every chain with a Station mission. The players choose to start a chain.
- Give each chain at least one failure branch and one choice branch. Keep it to 3 to 5 stages.
- Every mission stage needs rows that handle `success` and `fail` (or `any`). Add `timeout` and `lost` rows when they tell a different story.
- Write one short story line per row, in the past tense, for "So far:". The last two lines show.
- Page titles start with the chain title. Every page outcome has a `Result` (a `PageResult` of the chain) or a `Next`.
- Give a page a safe choice when it has costs. Use `Need { Tech = 1 }` next to every tech cost, like events.
- Put Arrival stages where a consequence should feel earned, not random. Use Arrival, not Return: on the run map the players do not come back (spec 2557).
- The compiler checks every reference between stages, pages, results and flags. The chain validation runs at the first chain check and shows errors in the overlay. Chains then stay off until the game restarts.
- A stage's ship spawner can name a mod design (spec 76): `Ship = hc_<design>`, or `ShipCriteria { UseLocalFactionWeights = true; Tags = [hc_<design>] }` for the local faction's copy. A name that no built-in ship has is a content error at load.
