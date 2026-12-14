# The Operation: a brainstorm

Status: brainstorm, not a spec. Nothing here is a requirement. The numbers are examples to show scale, not tunables. Expanded on 2026-11-29: section 10 ties each part to the code and marks each claim, section 11 lists the overlaps with the other pressure systems, section 12 proposes one design with the storyteller (`docs/storyteller.md`, section 11), and section 13 gives first versions of the strongest parts.

The question: how does the structure of Eldritch Horror fit Hot Cargo, with no supernatural theme? The answer in one line: **each run, one corporate Director takes your case and runs an operation against you, and you race to break it before you reach the Buyer.**

## 1. The idea in short

- At the start of a run, the corporation names a **Director**. The Director has one rule twist, three **leads** you can work against, and one **final move** at the Buyer.
- **Notoriety** is the clock. It already exists: the sum of all heat gains in the run (`spec/08-tech-value-and-selling.md`, requirement 19). Each threshold of notoriety gives the Director one **move**. No new clock.
- The Director puts **assets** in systems ahead of you: listening posts, relay pickets, informant stations. Take an asset down, or it **reports** when the lockdown line passes it.
- You collect **intel** from captured hunters, flight recorders and comms. Spend it to reroll a gamble, or keep it to work a lead.
- Each lead you close takes one piece off the final move. Close all three, and the deal at the Buyer is clean.

```mermaid
flowchart LR
  start([Run start: the Director is named]) --> arrive[Arrive in a system]
  arrive --> look[See assets, leads and tips on the galaxy map]
  look --> act{What do you do here?}
  act -->|take down an asset| assetdown[Asset gone: it never reports]
  act -->|work a lead| lead[Lead closed: one piece off the final move]
  act -->|missions, trade, salvage| normal[Normal play: heat and notoriety rise]
  assetdown --> jump
  lead --> jump
  normal --> jump
  jump[Jump to the next system] --> line[The lockdown line moves]
  line --> report[Assets behind the line report]
  report --> move{Notoriety threshold passed?}
  move -->|yes| dmove[The Director makes a move]
  move -->|no| next
  dmove --> next{Buyer system?}
  next -->|no| arrive
  next -->|yes| finale[Final move: what is left of it]
```

## 2. What makes Eldritch Horror work

Eldritch Horror is a co-op board game. Players travel the world and race an Ancient One that wakes up when the doom track reaches zero. Six engines make it tense (checked 2026-11-29 against the official [Reference Guide](https://images-cdn.fantasyflightgames.com/ffg_content/eldritch-horror/EH01%20Reference%20Guide.pdf) and a [copy of the Rulebook](https://cdn.1j1ju.com/medias/b4/2e/17-eldritch-horror-rulebook.pdf)):

1. **One villain per game sets the rules.** Each Ancient One has its own Mystery and Research decks; some also have a Special Encounter deck. When it awakens, most add a Final Mystery; Azathoth ends the game at once. The same board plays differently.
2. **A doom track that moves.** Each round one Mythos card resolves. Doom moves when the card advances the omen (1 for each open gate of the new omen), and through card text, reckoning effects, the Ancient One sheet and a defeated investigator. At 0 the Ancient One awakens; that is not a loss by itself.
3. **Gates that grow when you ignore them.** Gates open on the map. An open gate spawns monsters and adds doom. Players close gates, or let them grow.
4. **The omen track cycles colors.** A Mythos card with the omen icon moves the omen one step. Each open gate of the new omen adds 1 doom (Reference Guide). The track starts on green; the order green, blue, red, blue comes from fan pages that we could not open, so it is not confirmed. Players see the next omen and plan for it.
5. **Clues are a currency with two uses.** A clue rerolls one die, or it pays for a step of a mystery. Each spend now is a spend that the mystery does not get.
6. **Mysteries are the way to win.** Solve three mysteries (the Ancient One sheet sets the number), and you win. Each mystery asks for a different kind of action. Other ways to lose: all investigators out, a card effect (often a Rumor), or an empty Mythos deck.

Two smaller engines fit too:

- **Conditions:** a deal or a blessing that helps now and has a card that can turn bad later ("Debt", "Dark Pact").
- **Rumors:** a timed card on the map. Deal with it in time, or a bad result happens.

## 3. The mapping

| Eldritch Horror | Hot Cargo version | What it reuses | What is new |
|---|---|---|---|
| Ancient One | **The Director** (one per run) | the corporation, hunters, heat stages (`spec/10-corporate-response.md`) | the Director pick, its rule twist, its hails |
| Doom track | **Notoriety thresholds** give the Director moves | notoriety (requirement 19) | thresholds, the move list |
| Gates | **Corporate assets** in systems ahead | Listening Post mission, blockade (requirement 915), relays, stations | asset markers on the map, the report effect |
| Gate opens a monster | **An asset reports** when the lockdown line passes it | the lockdown line (requirement 2557) | the report effect |
| Omen track | **The sweep** (optional): one system archetype per jump | the 4 archetypes (`spec/27-system-archetypes.md`) | the sweep marker |
| Clues | **Intel**, a physical item in the hold | Flight Recorder item (requirement 1100), item actions (requirement 1111) | the Intel item, its two uses |
| Mysteries | **3 leads** per Director | archetype missions, chain stages, hand-overs | lead markers, lead missions |
| Final battle | **The final move** at the Buyer, smaller for each closed lead | the Buyer, hunter waves, Strike stage | the finale pieces |
| Conditions | **Favors** with a bill that comes due | callbacks memory (requirements 2500 to 2510), debt | a `Favor` memory kind |
| Rumors | **Tips**: timed chances and threats on the map | events, relic ship, run map bands | tip markers |
| Monsters on the map | **Hunters**, as now | hunter waves | nothing |
| Investigators | **Your ships and crew** | co-op | nothing |

Most rows reuse something that exists. The new parts are mostly content and markers.

## 4. The parts, one by one

Each part has a main version, alternatives, and a note on whether to cut it from a first build.

### 4.1 The Director

**Main version.** The run intro names the Director and its rule twist in one line. A Director line in the heat panel shows the name and the next move: "THE TRACKER — next move at notoriety 200 (now 164)".

The Director hails now and then from a hunter ship and names what you did. It uses the callbacks memory: "You let the *Varga* go at Kepler. She talked." This gives the corporation a face with no new fiction.

**Alternatives.**

- ⚪ **Hidden Director.** The run starts with "a Director took your case". The first 2 intel reveal which one. Before that, the twist works, but you do not know its name. This is the Arkham Horror "who is behind this" beat. Risk: a silent rule breaks requirement 2211 (every effect is visible). Fix: the effect shows, only the name hides.
- ⚪ **Pick your Director.** The new career screen lets the players pick the Director, or "random". Good for players who want to try one.
- ⚪ **Director by difficulty.** Some Directors are harder. The vanilla difficulty picks from a pool.

**Cut?** No. The Director is the core of the idea.

### 4.2 The clock: notoriety thresholds

**Main version.** Every `N` notoriety (for example 100) gives the Director one move. A run gains about 450 notoriety with the defaults (BALANCE.md, finding 12 puts the Buyer tech value at 0.81 of a ship, which needs about 450). So a run has about 4 moves [model]. The 2026-11-15 co-op playtest gained about 105 notoriety per sector, 62 % of it from time heat [play]. Waiting adds time heat, and time heat adds notoriety, so waiting moves the clock too, but only below heat 100: at the top a gain adds nothing, and notoriety stops (`Run.AddHeat`, `src/HotCargo/Core/Run.cs`) [code]. This keeps requirement 2203: waiting does not solve.

**What a move is.** One move from the Director's list. Examples:

- place a new asset in a system ahead;
- upgrade an asset (a listening post becomes a relay picket);
- bring a favor bill due now;
- add one hunter to the Buyer's defense (one piece of the final move);
- start a tip that works against you.

**Alternatives.**

- ⚪ **Steps as the clock.** One move per band that you enter. Simple and predictable, but it ignores how loud you play.
- ⚪ **Heat stages as the clock.** One move each time the Strike stage starts. It ties the Director to heat, but heat already has a lot of jobs.
- ⚪ **Both.** One move per band, plus one extra move per 150 notoriety. Loud play gets more moves.

🟢 Recommendation: notoriety. It is the one number that sums up how loud the run was, it exists, and it never goes down.

### 4.3 Corporate assets (the gates)

**Main version.** When you enter a band, the Director places 1 or 2 assets in systems of the next bands. Each asset shows on the galaxy map: an icon and a tag under the system name, like the HOT ZONE tag (requirement 645) and the relay lockdown tags (requirement 953).

Asset kinds, each one built from a thing we have:

| Asset | In the world | Take it down | Report when the line passes it |
|---|---|---|---|
| **Listening post** | a corporate post in a cloud (a new spawn: the Listening Post mission's post is a faction scout ship, `MISSIONS.md`) | destroy it, or scan it for intel with a sensor array | heat +15 on your next arrival |
| **Relay picket** | 2 hunters parked at a relay (blockade, requirement 915) | destroy or bribe them | the next system starts with a blockade |
| **Informant station** | a station whose dock officer sells sightings | pay the officer, or finish a chain at the station | informant chance +10 % on contracts for 2 jumps |
| **Corporate depot** | a depot with platforms (`ChainDepot`) | destroy it; it drops supplies | the Buyer's defense gets one more ship |
| **Tracking buoy** | a buoy at the relay that you came in through | shoot it before you jump out | the next hunter wave spawns closer |

**The tension.** The lockdown line closes the systems behind you (requirement 2557). An asset in a system that you skip stays behind the line and reports. So every route choice is also "which asset do I let report". This is the Eldritch Horror gate rule, and the lockdown line does the work.

**Alternatives.**

- ⚪ **Assets only in your path.** An asset sits only in your current system. Simpler, but the route choice loses its tension.
- ⚪ **Visible reach.** An asset reports at once when you enter a system next to it, not when the line passes it. More pressure, less planning.
- ⚪ **Assets that grow.** An asset that reports becomes a bigger asset in the next band (a post becomes a picket). Closer to Eldritch Horror, more to track.

```mermaid
stateDiagram-v2
  [*] --> Placed: Director move or band entry
  Placed --> Seen: system enters sensor or map view
  Seen --> TakenDown: destroyed, bribed or scanned
  Seen --> Passed: the lockdown line passes its system
  Placed --> Passed
  Passed --> Reported: report effect lands
  TakenDown --> [*]: may drop intel
  Reported --> [*]
```

**Cut?** No. With the Director and the leads, assets are the minimum that makes the map tense.

### 4.4 The sweep (the omen track)

**Main version.** A marker cycles the 4 archetypes, one step per jump: Trade Hub, Mining Belt, Solar Zone, Deep Space. Assets in systems of the current sweep type report twice as hard, and favors tied to that type come due. The galaxy map shows the current and the next sweep type, so you plan one jump ahead.

**A closer copy, from Spirit Island.** The sweep has three steps on one archetype: watch, build, strike. On "watch", assets appear in that archetype. On "build", they upgrade. On "strike", they report. In Spirit Island the Explore card shows only when it acts; players see where the next Build and Ravage come ([rulebook text](https://www.rulespal.com/spirit-island/rulebook)). So you see the next two steps, not the first. This is clear, but it is a second track.

**Alternatives.**

- ⚪ **Sweep by faction.** The sweep cycles the factions instead. It ties into hot zones (requirement 641) and shelter (requirement 643).
- ⚪ **No sweep.** Assets report only when the line passes them.

🟠 Recommendation: cut the sweep from a first build. It is the part that most risks requirement 2212 (simple and short), and the line already gives a clear "when". Add it later only if runs feel flat.

### 4.5 Intel (the clues)

**Main version.** Intel is a physical item: a **Data Shard** in the hold, one unit to a storage slot, like the Flight Recorder (requirement 1100). Because it is cargo:

- pirate thieves can steal it (`spec/63-pirate-thieves.md`);
- a destroyed storage bay drops it as a crate;
- a move to another system leaves loose shards behind [assumed: requirement 2520 covers only tech; check what vanilla does with a loose crate of another item];
- the tech watch list does not show it, so it is less safe than tech. That is fine.

**Sources**, all from systems we have:

| Source | How | Intel |
|---|---|---|
| A hunter that surrenders | its yield (requirement 572) gives a shard next to its fuel | 1 |
| A hunter that you take over | its logs (the takeover of requirement 2280) | 1 |
| A flight recorder | Sundive or The Black Box: "Read the recorder" in the hold, the recorder is used up | 1 |
| Listen to patrol chatter | a good listen with a sensor array (EVENTS.md, 34) | 1, once per system |
| A listening post asset | scan it instead of destroying it | 2 |
| The hacker | a new row on his page (requirement 931): intel for money | 1 |
| Abandoned ships | rare hulk loot | 1 |

**Uses.**

1. **Reroll.** Use one shard in the hold ("Use the intel") while a gamble is open: a bluff, a surrender demand, an event roll, a sting roll at a fence. The gamble rolls again, and you keep the second roll. This is the Eldritch Horror clue reroll.
2. **Work a lead.** A lead asks for 1 to 3 shards to find its target (section 4.6).
3. **Read the Director.** One shard shows the Director's next move on the map before it happens. This is the Into the Breach rule: you see the enemy's move, then you act.

**The choice.** A shard spent on a reroll is a shard that a lead does not get. Neither use is always right (requirement 2209).

**Alternatives.**

- ⚪ **Intel as a number.** A counter in the heat panel. Simpler, but it is out of the world (requirement 2205) and cannot be stolen.
- ⚪ **Intel with a type.** Shards name an archetype or a faction, and a lead asks for the matching type. Closer to Eldritch Horror, more to read.
- ⚪ **Intel decays.** A shard fades after 2 jumps, like the reports of enemies that learn (requirement 1923). It stops hoarding but adds a timer.

**Cut?** Keep it, with only uses 1 and 2. Use 3 is a good later add.

### 4.6 Leads (the mysteries)

**Main version.** Each Director has 3 leads. One lead is active at a time. A lead has two steps:

1. **Find it.** Pay its intel (1 to 3 shards). The lead target shows on the map in a system ahead.
2. **Close it.** Go there and do its mission before the line passes that system.

Each lead uses a mission that exists, with the Director's skin on it:

| Lead kind | Mission it reuses |
|---|---|
| Steal a file | Sundive (recover the recorder) or `ChainBlackBox` |
| Catch a courier | `ChainCourierHit` (careful targeting) or Prototype Retrieval |
| Hold a relay while you upload | Hold the Pass, or Drone Siege at a relay |
| Raid a site | Raid the Lair, `ChainDepot` |
| Turn an officer | a chain page with a clear deal |
| Plant a fake | a hand-over (requirement 1102) with a new item |

**Graded result.** Each closed lead takes one piece off the final move. This is the Arkham Horror LCG rule: the scenario ends in one of several resolutions, never only win or loss.

```mermaid
flowchart TB
  L0[0 leads closed] --> F0[Final move in full: flagship, twist, extra waves]
  L1[1 lead closed] --> F1[Flagship and twist]
  L2[2 leads closed] --> F2[Flagship only]
  L3[3 leads closed] --> F3[Clean deal: the Director hails and concedes]
```

**Alternatives.**

- ⚪ **All or nothing.** Close all 3 for a clean deal, else the full final move. Closer to the board game, harsher.
- ⚪ **Leads as a chain.** The 3 leads are one story chain (CHAINS.md) that runs across bands. Reuses the chain system as it is.
- ⚪ **Lead choice.** Each step offers 2 leads, and you pick one. More agency, double the content.

**Cut?** No. Leads are how you fight back.

### 4.7 The final move (the final battle)

**Main version.** At the Buyer system, the Director plays what is left of its final move. Pieces, in the order that leads remove them:

1. **Extra waves:** one more hunter wave at the arrival. Not during the sale: the run is won when the crew deliver the first units (requirement 6) [code].
2. **The twist:** the Director's own final rule (section 5).
3. **The flagship:** a named corporate ship, tier + 2, with the Director aboard. It hails before it fights.

Requirement 2203 holds: the final move can make you lose. It never gives an exit by itself.

**Alternatives.**

- ⚪ **A deal instead of a fight.** The Director offers to buy your tech at the Buyer, for a sure but lower score. A real choice at the end.
- ⚪ **The flagship hunts you earlier.** With 0 leads closed, the flagship joins the Strike stage from the last band before the Buyer, like the rebel flagship of FTL.

### 4.8 Favors (the conditions)

**Main version.** A favor is help now with a bill later. It is a new memory kind (`Favor`) in the callbacks memory (requirement 2500 names this as the way to add a kind). Sources:

- a smuggler hides your trail: heat −30 now;
- a faction officer looks away: this asset does not report;
- the hacker gives a free outage.

**The bill** comes as a callback in a later sector, like An Old Debt (requirement 2506): carry this crate, do not fight that ship, hand over 1 tech. A refused bill turns the favor-giver into an informant: the Director gets one free move.

**Alternatives.**

- ⚪ **Favors from the Director.** The Director offers a deal: "Give me the name of the ship that ran, and I call off this wave." A betrayal of a memory for safety. Strong story, and it fits the callbacks memory.
- ⚪ **Bills by sweep.** If the sweep exists, a favor names an archetype, and its bill comes due when the sweep reaches it. You can see it coming.

**Cut?** Yes, from a first build. The callbacks memory already gives "it comes back later". Favors add most value once the Director works.

### 4.9 Tips (the rumors)

**Main version.** A tip is a timed marker on the map, from an event, a listen or a shard: "A corporate vault convoy passes Phi Pulesti in 2 jumps." The system is 2 bands ahead. Be there at the right jump:

- **chance:** steal tech from the convoy, a rare way to gain tech next to Old Handshake (EVENTS.md 14), the relic ship and the Rumoured Stash (1 unit with chance 0.5, requirement 973) [code] (rare, requirement 2210);
- **threat:** a tip you miss works for the Director, for example "the convoy delivers reinforcements to the Buyer".

**Alternatives.**

- ⚪ **Tips only as chances.** No threat when you miss one. Softer.
- ⚪ **Tips you buy.** Fences and informants sell tips for money.

**Cut?** Optional. Tips are cheap to build from the event system, and they give a reason to take a less safe route.

### 4.10 The minimum and the full build

| Part | Minimum build | Full build |
|---|---|---|
| Director with a twist | yes | yes |
| Notoriety moves | yes | yes |
| Assets | 2 kinds | 5 kinds |
| Intel | reroll and leads | plus read the Director |
| Leads | 3, graded | 3, graded, with a choice each step |
| Final move | yes | yes |
| Sweep | no | maybe |
| Favors | no | yes |
| Tips | no | yes |

## 5. Directors

Each Director makes one habit costly. That is the design rule: a Director answers a dominant habit (requirement 2209), and a run under that Director pushes you to play another way. The twist is one sentence. Everything it does shows in the world (requirement 2211).

### 5.1 The summary

| Director | Habit it answers | Twist (one line) | Asset it likes | Final move |
|---|---|---|---|---|
| **The Tracker** | hold all the tech in one ship | each unit above 4 in one ship pings: hunters spawn closer | tracking buoy | the vault tech goes quiet: tech in storage decays 2× during the sale |
| **The Hound** | let hunters flee, pay off, bluff | reports of enemies that learn never fade | relay picket | the flagship knows every habit you showed in the run |
| **The Auditor** | farm money, take loans | money gains add notoriety; bribes cost more | informant station | buys your mercenaries and hired ships away at the Buyer |
| **The Broker** | do every contract | informants on contracts are 2× as likely | informant station | the Buyer is a double agent unless a lead proved otherwise |
| **The Warden** | wait in a system, kite at a relay | closed systems send their hunters 2× faster | relay picket | the Buyer's relays lock until the flagship dies |
| **The Cleaner** | salvage everything | corporate scavengers burn wrecks and loose cargo early | corporate depot | the Buyer's system has no wrecks to salvage, and debris burns |
| **The Infiltrator** | lean on friends, hires and held tech | a joined or hired ship can be a plant | informant station | one of your hired ships turns at the sale |
| **The Negotiator** | fight every hunter | hunters always hail first, and deals raise notoriety less | none: no assets, more hails | an offer to buy all your tech for a sure score |

### 5.2 The Tracker (the tech is the problem)

The corporation put beacons in its own prototypes. You carry them.

- **Twist.** Each ship that holds more than 4 units "pings" at each jump. A ping shows as a pulse on the ship and a chat line. The next hunter wave spawns at the near end of the spawn range (requirement 32) and goes for the ship that pinged (requirement 2242 does this already).
- **What is new [code].** Hunters already spawn near the ship with the most tech (requirement 2242, `SimQueries.AnchorShip`) and prefer ships with a vault × 3 (requirement 34, `VaultTargetFactor`). So the twist adds only the near spawn and the count per ship. The heat multiplier reads the fleet tech (requirement 26), so a split does not lower heat now; under the Tracker it lowers the pings.
- **Habit it answers:** all the tech in one big ship. Under the Tracker, you split the tech, sell some, or accept the pings.
- **Leads:**
  1. **The frequency.** A lab station has the beacon frequency. Hand over 1 tech for research (The Archive, EVENTS.md 27) or steal it (`ChainCourierHit`). Result: pings show the next ping time.
  2. **The decoy.** Plant a fake ping: carry a Tracer Beacon (requirement 1116) to a relay in another system and leave it there. Result: one ping goes to the wrong place.
  3. **The burn.** Strip the beacons in a sun's heat zone: hold a vault at depth 0.2 for 20 seconds (Sundive depth rules, requirement 223). Risk: the vault can burn. Result: pings stop.
- **Hails:** "Your vault sings, thief. Every jump."
- **Why first:** its rule is about the tech you carry, the heart of the mod, and its leads reuse three systems that exist.

### 5.3 The Hound (it learns from every hunter that gets away)

- **Twist.** Under the Hound, reports of enemies that learn (`spec/67-enemies-learn.md`) do not fade after 2 jumps (requirement 1923). A hunter that flees and reports teaches every hunter after it.
- **Habit it answers:** fights that the hunters live to report. A hunter that gets away costs you for the whole run. A hunter that you kill or capture costs nothing.
- **What exists [code].** A ship reports when its call for help completes or when it starts to flee (requirement 1922). A pay-off, a bluff or a surrender makes no report, so the Hound does not answer mercy. Its first version is one tunable: `Tactics.ReportJumps` (2) set to "never fade" (section 13.1).
- **Leads:**
  1. **The logbook.** Capture a hunter alive (surrender or takeover) and read its log. Result: one reported habit is wiped.
  2. **The scouts.** Kill every reporting scout (requirement 910) in one system before it reaches a relay. Result: the next report does not happen.
  3. **The kennel.** Raid the hunter depot (`ChainDepot` skin). Result: the flagship comes without its learned habits.
- **Hails:** "The *Kestrel* ran from you at Mira. She told me you kite."
- **Final move:** the flagship carries every habit you showed, all at once.

### 5.4 The Auditor (it follows the money)

- **Twist.** Each money gain above one event money unit adds notoriety (not heat). So a rich run makes the Director move more often. Bribes and pay-offs cost 1.25×.
- **Habit it answers:** farm missions for money, take loans and never repay.
- **Leads:** go through the banks. Steal a ledger from a lender's courier (Repossession reversed), pay a debt in full at a lender station, or make a collector (requirement 1407) defect with a clear deal.
- **Final move:** at the Buyer it outbids you: every hired ship and mercenary leaves your side.
- **Risk:** it punishes a reward. Keep the notoriety gain small, so it reads as "loud money", not as a fee on play (requirement 2208).
- **Conflict:** money as an input is the wealth input that Yarden rejected for the storyteller (`docs/storyteller.md`, section 7, the first row of "What Hot Cargo takes"). Keep the Auditor out of the first Directors.

### 5.5 The Broker (it works through people)

- **Twist.** Informant chance on contracts × 2. Off the Books stings are more likely.
- **Habit it answers:** take every contract in a system.
- **Leads:** go through faction chains and shelter. Finish a story chain at a station of a faction that likes you, turn an informant at a station, or find the Broker's courier.
- **Final move:** the Buyer is a double agent. The sale goes through, but a hunter wave arrives with the crew that carry the tech. Close lead 3 ("proof") to remove it.

### 5.6 The Warden (it owns the lockdown)

- **Twist.** A closed system sends its hunters in 3 seconds, not 6 (requirement 2560), and the closed wave is one stage higher. Both are tunables now: `Journey.ClosedWaveDelaySeconds` (6) and `Journey.ClosedWaveStage` (Hunt) [code]. The line rules stay: at heat 100, two choices stay open (requirement 2558, user rule).
- **Habit it answers:** park at a relay and wait for a clean jump.
- **Leads:** steal lockdown codes (a hand-over at a military station), hold a relay against a picket (Hold the Pass at a relay), or sabotage a relay node.
- **Final move:** the Buyer's relays lock until the flagship dies. Requirement 2203: a crew that cannot win, loses.

### 5.7 The Cleaner (scorched earth)

- **Twist.** Corporate scavengers (the scavengers of `spec/56-scavengers.md` in corporate paint) burn wrecks and loose cargo after 60 seconds, not 90 (requirement 1331), and they shoot back. 60 is the validation floor of `Scavenge.CooldownSeconds` (requirement 1331) [code]; a shorter time needs a change to that rule.
- **Habit it answers:** salvage every wreck after every fight.
- **Leads:** follow a cleaner ship to its depot, save one wreck site from the burn, or catch the Cleaner's tug.
- **Risk:** players read "less loot" as a punishment. It needs a clear upside: a cleaner ship that you kill drops a full hold.

### 5.8 The Infiltrator (the mole in the fleet)

- **Twist.** A ship that joins you (requirement 1361), a hired ship, or a friend that holds your tech (requirement 574) has a chance to be a plant. A plant shows a tell: it hangs back, it hails a relay, it drifts toward hunters.
- **Habit it answers:** lean on friends and held tech.
- **Leads:** find the handler (listen to comms near three friendly ships), expose one plant, or feed false routes through a known plant.
- **Final move:** one hired ship turns at the sale.
- Note: this Director is the quest "The Mole" from the quests brainstorm, grown into a whole run.

### 5.9 The Negotiator (the soft hand)

- **Twist.** Every hunter hails first and offers a deal. Bluffs have a lower chance (requirement 565). Pay-offs drop heat as now.
- **Habit it answers:** fight every hunter. The Negotiator makes talk the cheap path, then makes you pay for it in the finale.
- **Final move:** an offer at the Buyer. "Sell me the lot. I pay 2× tech value per unit, and you walk away." The Buyer pays 4× (requirement 7). Take the sure deal, or fight for the full score.
- This is the only Director whose finale is a choice, not a fight.

### 5.10 Out there

- ⚪ **The Rival.** Not a Director, a second thief crew with its own stolen tech, on the same map, going to the same Buyer. It follows the players' rules (requirement 2207): the lockdown line closes behind it too, hunters chase it, and its heat shows on the map. Whoever reaches the Buyer first gets the price. Close leads to slow it, or ally with it. Big work, strong co-op story. Builds on the Magpies (EVENTS.md 7).
- ⚪ **Two Directors.** On hard difficulty, two Directors share the case, and their twists stack. Like the Stellaris end-game crises, which come after the end-game year (default 2400) and a delay that sources give as 25 or 50 years ([overview](https://gamerempire.net/stellaris-when-does-the-crisis-start/); the official wiki did not load, so the delay is not confirmed).
- ⚪ **The Director remembers you.** The next run's Director names what you did last run. It needs data across runs, which the mod does not keep. Park.

## 6. A sample run

The Tracker, a two-player co-op run on the 6-step run map.

```mermaid
timeline
  title A run against The Tracker
  Step 1 (start) : The run intro names The Tracker
                 : 8 units, 4 in each player ship, so no pings
                 : A listen gives the first Data Shard
  Step 2 : A tracking buoy sits at the relay ahead
         : You shoot it before you jump
         : A hunter surrenders and gives a second shard
  Step 3 : Notoriety 100, first move - a listening post in a Solar Zone ahead
         : You pay 2 shards, and lead 1 shows at a lab station
         : You skip the post's system. The line passes it, and it reports - heat +15
  Step 4 : Lead 1 done - the courier hit gives the frequency
         : Notoriety 200, second move - a relay picket in the next band
         : The bluff fails, you spend a shard to reroll, it works
  Step 5 : One player moves 6 units into one ship to make room, and it pings
         : Notoriety 300, third move - one more ship for the Buyer
         : No intel for lead 2, so you go to the Buyer with 1 lead closed
  Step 6 (Buyer) : The final move - the flagship and the twist, no extra wave
                 : The flagship hails - Your vault sings, thief
                 : You sell 5 units and win
```

The same run as a map. Rectangles are systems, the label is the archetype. A red mark is an asset, a blue mark is a lead.

```mermaid
flowchart LR
  s1[Start: basic] --> a2[Trade Hub]
  s1 --> b2[Mining Belt: buoy]
  a2 --> a3[Solar Zone: post]
  b2 --> b3[Trade Hub: lead 1 lab]
  b3 --> a4[Deep Space]
  b3 --> b4[Mining Belt: picket]
  a3 --> a4
  a4 --> a5[Solar Zone]
  b4 --> a5
  a5 --> buyer[Buyer]
  classDef asset fill:#fdd,stroke:#c00
  classDef lead fill:#ddf,stroke:#00c
  class b2,a3,b4 asset
  class b3 lead
```

## 7. Inspirations

| Game | What it does | What we take |
|---|---|---|
| **Eldritch Horror** | Ancient One, doom, gates, omen cycle, clues, mysteries ([Reference Guide](https://images-cdn.fantasyflightgames.com/ffg_content/eldritch-horror/EH01%20Reference%20Guide.pdf)) | the whole structure (section 3) |
| **Arkham Horror: The Card Game** | an agenda deck (the villain's progress, 1 doom each Mythos phase) against an act deck (advanced with clues); scenarios end in one of several numbered resolutions; a campaign log ([Rules Reference](https://cdn.1j1ju.com/medias/7b/15/e6-arkham-horror-the-card-game-rules-reference.pdf)) | graded results (section 4.6); the callbacks memory is our campaign log |
| **FTL** | the rebel fleet advances with each jump, in every sector; in the last sector the flagship moves on the map, and its fight has three stages ([Wikipedia](https://en.wikipedia.org/wiki/FTL:_Faster_Than_Light): "a multi-stage fight") | the lockdown line is the fleet; the final move is the flagship |
| **Into the Breach** | enemies move and show their attacks; the player acts; then the attacks land ([Wikipedia](https://en.wikipedia.org/wiki/Into_the_Breach)) | intel use 3: read the Director's next move |
| **Slay the Spire** | the act boss's portrait shows at the top of the map; you build toward it ([wiki](https://slaythespire.wiki.gg/wiki/Bosses)) | the run intro names the Director, and you plan the run around its twist |
| **Stellaris** | end-game crises (Prethoryn Scourge, Contingency, Unbidden), each with its own rules and its own way to beat it ([overview](https://gamerempire.net/stellaris-end-game-crisis-explained/)) | one Director per run, each a crisis with its own rules |
| **XCOM 2** | the Avatar Project: a bar of 12 blocks that facilities fill; destroying a facility removes its blocks; a full bar starts a countdown to defeat ([UFOpaedia](https://www.ufopaedia.org/index.php/Avatar_Project_(XCOM2))) | assets on the map, and taking them down is the way to slow the Director |
| **Darkest Dungeon** | stress 0 to 200, an affliction (or a virtue) at 100, positive and negative quirks ([wiki](https://darkestdungeon.wiki.gg/wiki/Stress)) | favors: help now that leaves a mark |
| **Spirit Island** | invader cards name land types and move through ravage, build and explore; the build and ravage lands show a step ahead ([rulebook text](https://www.rulespal.com/spirit-island/rulebook)) | the sweep, if we build it (section 4.4) |
| **Pandemic** | one epidemic in each equal pile of the player deck, so they come at known intervals; intensify puts the infection discards back on top, so the worst spots hit again ([rules](http://images-cdn.zmangames.com/us-east-1/filer_public/25/12/251252dd-1338-4f78-b90d-afe073c72363/zm7101_pandemic_rules.pdf)) |
| **Left 4 Dead** | the AI Director paces the threat in four phases: build up, sustain peak, peak fade, relax (30 to 45 s), then again ([Booth, Valve 2009](https://steamcdn-a.akamaihd.net/apps/valve/2009/ai_systems_of_l4d_mike_booth.pdf)) | the Pacer gaps and the arrival grace already give the relax phase; the Director needs no fifth clock |
| **Shadow of Mordor** | the Nemesis system: an enemy that survives a fight remembers it ([Wikipedia](https://en.wikipedia.org/wiki/Nemesis_system)) | the Hound and the callbacks memory: a hunter that got away comes back knowing you | notoriety thresholds at known points |

## 8. Risks to the pillars

| Pillar | Risk | Answer |
|---|---|---|
| 2212 Simple and short | assets, intel, leads, the sweep and favors are a lot of new words | the minimum build (section 4.10); cut the sweep and favors first |
| No second clock (coordinator rule) | a doom track next to heat | notoriety is the clock, and it exists |
| 2211 Every effect is visible | the Director's twist acts behind the scenes | the twist shows each time it acts: a ping pulse, a chat line, a tag |
| 2203 Losing is fine / waiting does not solve | a Director that stalls if you wait | time heat adds notoriety, so waiting brings moves |
| 2208 Fix the cause, never punish the habit | each Director makes one habit costly | the twist changes the odds, never adds a fee; each Director has an upside path. Still open: the pillar asks to fix the cause of a habit, and a Director answers it with a cost. That needs the player's yes before a build |
| 2209 No dominant choice | one Director could make one route always best | playtest each Director; the graded finale keeps every path open |
| 2210 Rare things stay rare | tips that give tech | at most one tech tip per run |
| 2204 Short co-op runs | leads add travel | leads use systems ahead, never a detour back (the line forbids it) |
| 2205 In the world | intel as a number | intel is a shard in the hold |

## 9. Open questions

1. **Scope.** Start with the minimum build (Director, notoriety moves, 2 asset kinds, intel, 3 leads, final move)?
2. **First Director.** The Tracker, as recommended? Or another one?
3. **Visible or hidden Director.** Name it at the start, or reveal it with intel?
4. **Graded or all-or-nothing.** Should each closed lead take one piece off the final move, or only all 3?
5. **Intel as an item.** Is a Data Shard in the hold right, with thieves and losses, or a plain counter?
6. **Always on, or a run option.** Every run has a Director, or a new career option turns it on?
7. **The Negotiator's deal.** Is a finale that is a choice, not a fight, OK?
8. **The Rival.** Worth a separate brainstorm?

## 10. Grounding: what exists and what is new

Added on 2026-11-29. Each claim has a mark:

- **[code]**: checked in the code or the rules on `main` (merged into this branch on 2026-11-29).
- **[play]**: from playtest telemetry. The main source is the 2026-11-15 co-op playtest (telemetry run `r20261114-212053-eb3e`, 2 players, 3 sectors, about 3 hours). The 2026-11-24 co-op playtest has no pulled telemetry, so nothing here comes from it.
- **[model]**: from the economy model in `BALANCE.md`, not from real play.
- **[assumed]**: not checked. A build must check it first.

Size of the new work: **S** is tunables, strings and one or two read sites. **M** is a pure model with unit tests, area code and one game test. **L** is new spawns, AI, missions or a new screen.

### 10.1 What each part reuses

| Part | Exists now | Mark | New work | Size |
|---|---|---|---|---|
| Director pick | A seeded pick per run: the outage roll uses the galaxy seed and the sector (requirement 920, `GameInit.RandSeed`). The run intro has a line per run option (requirement 684, `RunModes/Difficulty.cs`). | [code] | a `Director` row type, the pick, a saved ID in the run state, the intro line | S |
| Director twist as numbers | The Hound, the Warden, the Broker and the Negotiator change tunables that exist: `Tactics.ReportJumps` (2), `Journey.ClosedWaveDelaySeconds` (6) and `ClosedWaveStage` (Hunt), `Contracts.InformantChanceMin` and `Max` (0.05, 0.15), `Diplomacy.BluffChanceBase` (0.6). | [code] | an override layer that each read site asks (section 13.1) | S |
| Director twist as new rules | The Tracker ping, the Auditor money rule, the Cleaner's armed scavengers, the Infiltrator's plants, the Negotiator's "every hunter hails first" have no code. | [code] | new code in each area; the plants need AI | M to L |
| Notoriety clock | `RunState.Notoriety` sums every real heat gain (`Run.AddHeat`, `src/HotCargo/Core/Run.cs`). At heat 100 a gain adds nothing, so notoriety stops while heat stays at the top. | [code] | a threshold watch in the sim tick | S |
| Notoriety per run | About 450 at the Buyer: 0.25 + 0.14 × 1.75 h + 0.07 × N ÷ 100 = 0.81 gives N = 450 (requirement 19, `BALANCE.md` finding 12). | [model] | none | – |
| Notoriety in real play | 223 in 2 finished sectors and 7 minutes of a third. Time heat was 62 % of all heat gains, scout reports 7 %, fame 18 %. Stays were 58 and 111 minutes, against 17.5 in the model. | [play] | none | – |
| Moves | The Pacer gates big events (requirements 905, 906, `Pursuit/Pacer.cs`; 8 kinds in `PursuitTunables.Events`). Each existing beat has its own roll and its own tell: scout 910 to 913, blockade 915 to 919, relay lockdown mark 951 to 953, informant 104. | [code] | a "next roll succeeds" flag per beat (section 13.2) | S to M |
| Assets on the map | The relay lockdown mark already does most of it: one system ahead gets a mark, a tag under its name (RELAY CLOSED, RELAY TOLL, PIRATE RELAY), a tooltip and a chat line (requirements 951 to 953, `src/HotCargo/Relays`). Three areas patch `CareerGameModeManager.GetMapNodeText` for tags: `Factions/MapPatches.cs`, `Journey/LockdownMap.cs`, `Relays/RelayPatches.cs`. | [code] | new mark kinds and their effects | M |
| Report when the line passes | The line knows each system behind the furthest band (requirement 2557, `Journey/LineModel.cs`). The jump dialog collects warning lines from every area (`JumpWarnings.JumpLines`, requirement 1565). | [code] | a check at the system switch and one jump dialog line | S |
| Listening post asset | The Listening Post mission's post is a faction scout ship that follows the players, not a corporate post (`MISSIONS.md`, Listening Post). The Drone Siege post is a faction post in open space. | [code] | a corporate post spawn (rules) and its take-down | M |
| Relay picket asset | The blockade parks the first group of a Hunt or Strike at the needed relay (requirement 915). | [code] | a picket that waits before the stage (a forced blockade at arrival) | S |
| Tracking buoy asset | No buoy exists. | [code] | a rules spawn and its effect on the next spawn distance | M |
| Intel as an item | Mission items are resources, one unit to a storage slot (requirement 1100). Item actions exist (requirement 1111). Thieves take cargo (spec 63). | [code] | a new item, its actions, its sources | M |
| Loose shards after a move | Requirement 2520 covers only tech. What happens to a loose crate of another item after a move is not checked. | [assumed] | a check in vanilla `CareerGameModeManager` before relying on it | – |
| Intel sources | Patrol listen (requirement 1122, `Events/PatrolListen.cs`), call intercept (requirement 1300), hunter takeover (requirement 2280), the hacker page (requirement 931), the sensor notice of enemies that learn (requirement 1925). | [code] | one call from each source | S each |
| Reroll | Each gamble rolls in sim logic with its own seed: bluff (requirement 565), surrender demands (spec 37), event outcomes, Off the Books stings. No roll is kept as "open" after it resolves. | [code] | a reroll path per gamble; a gamble has no "open" state today | M |
| Leads | The missions exist: `ChainCourierHit`, `ChainBlackBox`, `ChainDepot` (`mod/chains/missions.rules`), Prototype Retrieval, Drone Siege, Hold the Pass and Raid the Lair (`mod/worlds`), Sundive (requirement 223). Hand-overs exist (requirement 1102). | [code] | a lead marker, a skin for each mission, the link to the final move | L |
| Final move | The Buyer is a station that spawns once on the first visit to the last band (`Journey/Buyer.cs`, requirement 2554). It has no defense of its own. No code exempts its system from heat, so the stages run there. The run is won when the crew deliver the first units of the sale (requirement 6), so "a wave during the sale" has almost no time: the final move must come at the arrival, before the sale. | [code] | the finale pieces and their spawns | L |
| Hails that name a past act | The callbacks memory: 5 kinds (`Spared`, `SparedPirate`, `PaidOff`, `Bluffed`, `Rescued`, `Events/MemoryModel.cs`), tokens `{mem_ship}` and `{mem_system}` (requirement 2502). | [code] | Director hail pages that recall a memory | S |
| Favors | Requirement 2500 says a later feature adds a memory kind without a new store. | [code] | a `Favor` kind, its pages and bills | M |
| Tips | Rumoured Stash already is a timed chance on the map: the "found first" chance grows with time (requirements 970 to 974). | [code] | a tip marker and the convoy | M |
| Heat panel line | `HeatPanel.ExtraLines` takes a line from any area; the stranded fleet line uses it (`Ux/UxArea.cs`). | [code] | one line | S |

### 10.2 Claims of the first draft that the code does not support

Each one is fixed in place above.

- Tips: "the only way to gain tech besides Old Handshake and the relic ship" is wrong. Rumoured Stash gives 1 tech unit with chance 0.5 (requirement 973, `Stash.LootTechChance`).
- The Hound: a ship reports when its call completes or when it starts to flee (requirement 1922). A pay-off, a bluff or a surrender makes no report. So the Hound answers fights that hunters live to report, not mercy.
- The Cleaner: 45 seconds is below the scavenger validation floor of 60 (requirement 1331).
- The Tracker: hunters already spawn near the ship with the most tech (requirement 2242) and prefer vault ships × 3 (requirement 34). The twist adds only the near spawn and the per-ship count.
- Notoriety: waiting adds notoriety only below heat 100 (`Run.AddHeat`).
- The listening post asset: the mission's post is a faction scout, not a corporate post.
- The games of sections 2, 4.4, 5.10 and 7, checked against their sources on 2026-11-29: Eldritch Horror doom does not move every round, and doom at 0 is not a loss by itself; Spirit Island shows the next build and ravage, not the next explore; the FTL flagship moves on the map in the last sector; the Stellaris "25 years" is a crisis delay that sources disagree on.

## 11. Overlaps with the other pressure systems

Ten specs and two docs touch the same pressure. Most of what The Operation needs exists in them. The table says where they agree with The Operation, where they conflict, and what needs no new design.

| System | What it does now | Agrees with The Operation | Conflicts | New design needed |
|---|---|---|---|---|
| Heat and stages (spec 9, spec 10, requirements 23 to 35) | the clock in a system; Warning, Hunt, Strike | the stages stay the in-system clock; the Director never adds a stage | a Director move that adds heat makes the stages come sooner, so it must use the existing heat sources | none |
| Strike waves and enemy AI (spec 23) | wave size by sector, groups, fuel, flee, call, focus, regroup | the final move uses the same waves | the Warden's "one stage higher" closed wave is a Strike at any heat: test it against requirement 35 ("dangerous but survivable") | none |
| Diplomacy (spec 37) | demands, pay-offs, bluffs, surrender, hails | the Negotiator works through these pages | a pay-off drops heat by 40 (requirement 593); the re-climb adds 40 notoriety, so a deal brings the next move sooner. Fair, but players must see it | none |
| The Pursuit (spec 51) | ramp, fleet factor, scout, blockade, outage, hacker, the Pacer | moves are Pursuit beats; every move asks the Pacer | **name:** spec 51 already calls the Pursuit "a director", and the code has `Pursuit/Director.cs` | name the fiction only (section 12) |
| Jump warnings (spec 58) | the jump dialog collects lines from every area | an asset that will report adds one line there | none | none |
| Storyteller step 1 (spec 62) | adapt minutes, pressure 0.85 to 1.25, on every hostile spawn | the Director's moves stay inside this band; the final move spawns go through the same scaling (requirement 1732) | a final move with a flagship of tier + 2 is a size change outside the band. Keep it fixed content, scaled once like every rules spawn | none for the band |
| Storyteller step 2 (`docs/storyteller.md`, parked) | a plan of one beat per system, Intel levels 0 to 3, presets, a name | the same idea: a planner on top of heat, with Intel that shows part of the plan | two Intel ideas (a level, an item); two sweeps (by archetype, by faction anger); a beat per arrival against a move per notoriety step | one combined design (section 12) |
| Enemies learn (spec 67) | reports of kite, part focus and cloud use, fading after 2 jumps | the Hound is this system with no fade | spec 67 says it is not the storyteller's Intel; the sensor notice (requirement 1925) already is a form of intel | none, if the notice stays separate |
| Tech watch (spec 69) | the HUD list of tech outside vaults | an Intel item is not tech and gets no line, as the draft says | none | none |
| Callbacks (spec 72) | memories that come back as a ship and a page | Director hails and favors are callbacks | the Pacer allows 4 callbacks per run; Director hails must not use that budget, or they starve the callbacks | a separate pacer kind for hails |
| Lockdown line (spec 74, requirements 2557 to 2566) | closes the bands behind and the choices by heat | assets report when the line passes them | none: the line is the user's rule, and the report reads it only | none |
| Relay lockdowns (spec 43, requirements 950 to 961) | one marked system ahead with a tag and a way out | the template of an asset | at most one mark at a time (requirement 951); assets want 1 or 2 | raise the limit, or count assets apart |
| Run modes (spec 34, requirements 680 to 684) | difficulty rows of factors, an intro line and a heat panel tooltip | the template of a Director row | **name:** `RunModes/PressureModel.cs` uses "pressure" for difficulty | none |
| Paid heat cuts (requirement 2230) | each recent buy weakens the next | a favor that cuts heat is a paid cut and takes the same factor | none | none |

What exists and needs no new design: the in-system clock (heat and stages), the run clock (notoriety), the pacing (the Pacer), the band (spec 62), the route pressure (the line), the beats (scout, blockade, relay lockdown, informant, outage, hacker), the memories, the jump dialog lines and the heat panel lines.

## 12. One direction with the storyteller

The Operation and the parked step 2 of the storyteller are one system seen from two sides. The proposal: build one, not two. The full proposal, with its layers, is in `docs/storyteller.md`, section 11 (draft PR [#424](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/424) "docs(storyteller): ground step 2 and join it with The Operation"). In short:

1. **The Director is the storyteller's name in the fiction.** It answers storyteller question 1 (a name) and question 8 (presets): each Director is a preset. Code names stay: the area stays `Storyteller`, and `Pursuit.Director` keeps its name.
2. **The notoriety clock times the plan.** A move is planned when notoriety passes a step, and it lands at the next system arrival. So the plan changes only at an arrival, as the storyteller draft asks (ST24).
3. **A move is a beat that exists.** The first moves are forced rolls of the scout, the blockade, the relay lockdown mark and the informant. No new spawn.
4. **Intel is one thing: a level that shows the next move.** The Data Shard item, the reroll and the leads come later, only if the moves play well.
5. **Assets, leads, favors, tips and the final move are later layers.** They are the content of a full Operation, and each needs L work.

User decisions that this keeps: step 1 only for now (this is a design, not a build); the band; no heat that grows with fleet size; no wealth input. The Auditor conflicts with "no wealth input", so it is out of the first Directors.

## 13. First versions of the strongest parts

Each first version uses only code that exists, plus the S work of section 10.1.

### 13.1 The Director as a run preset

**What.** At a new run the sim picks one Director from a list of rows. A row has a name, one line of text and optional overrides of existing tunables. Each read site that a Director changes asks the run for the override first. The first two rows need no new rules:

| Director | Override | Default now | Why this value |
|---|---|---|---|
| The Hound | `Tactics.ReportJumps` | 2 | never fade. Side links make the jump count of a run open, so no number is safe: the override is a "never" flag, not a value |
| The Warden | `Journey.ClosedWaveDelaySeconds`, `Journey.ClosedWaveStage` | 6, Hunt | 3 (the draft's number) and Strike: one stage higher |

**Where.** The row type and the pick go in `src/HotCargo/Storyteller` (pure pick in `StorytellerModel`). The Ai and Journey areas read the override through a `Run.Hooks` entry, because an area uses another only through a hook (`tools/area-deps.txt`). The intro line and the heat panel tooltip copy the difficulty line (requirement 684, `RunModes/Difficulty.cs`).

**Test.**

- Unit tests: the pick is the same for the same seed; a row without an override changes nothing.
- Game test `story-director` (sketch, from `ai-learn` and `journey-line`):

```
newgame run
wait 8
story_set Enabled true
story_director hound
# The Hound: a report does not fade after two jumps (spec 1923 with the override).
ai_report_now ...        # as in ai-learn
ai_reports_jump
ai_reports_jump
expect ai_report_kite == 1
story_director warden
# The Warden: a jump into a closed system queues a Strike after 3 s.
heat 60
line_jump closed
waitfor sector == 2 20
expect line_wave_stage == Strike
```

`story_director`, `line_wave_stage` and an equal test on a string are new test commands and fields. The other commands exist.

**Player text** (FTL voice, short):

- Run intro: "THE HOUND HAS YOUR CASE. Every hunter who sees you fight reports it, and the report never fades."
- Run intro: "THE WARDEN HAS YOUR CASE. Closed systems send a strike force, fast."
- Heat panel tooltip: "Director: The Hound. Hunter reports last the whole run."

**Co-op.** The pick is a `FastRand` from the galaxy seed, in the new-run hook, so every machine picks the same row. The run state saves the Director ID, and the career integrity hash includes it. No player input.

**Risks.**

- Pillar 2208 ("fix the cause, never punish the habit"). A Director answers a habit with a cost. That is the other way round from the pillar. It needs the player's yes before a build.
- Pillar 2212. A Director with only a number change is easy to miss. The intro line and the tooltip carry it.
- A Director that only changes numbers is a difficulty preset with a name. That can be enough for a first test of whether players notice it.

### 13.2 Moves on the notoriety clock

**What.** Each `NotorietyPerMove` of notoriety plans one move. The move lands at the next system arrival: the next roll of one existing beat succeeds. The beat comes with its own tell. A move asks the Pacer like every beat. When the Pacer refuses, the move waits for the next arrival.

| Move | Existing roll that the move forces | Tell that exists |
|---|---|---|
| A scout that reports | `ScoutChance` (0.5) at the next Warning (requirement 910) | REPORTING marker and chat line (requirement 911) |
| A picket at the relay | `BlockadeChance` (0.5) at the next Hunt (requirement 915) | center text and chat line with the relay (requirement 916) |
| A lockdown ahead | `Relays.ChancePerSystem` (0.15) at the next mark roll (requirement 951) | map tag and chat line (requirement 953) |
| A tip-off | the next contract accept rolls its informant (requirement 104) | the informant chat line |

**Tunables, with defaults from `BALANCE.md`:**

- `NotorietyPerMove` = **80**. The model sector gains about 35 (missions) + 24 (time) + 16 (contracts) + 4 (scout) = 79 notoriety (`BALANCE.md` finding 4 and finding 8) [model]. The 2026-11-15 playtest gained about 105 per sector [play]. So a move comes about once per sector in both.
- No cap tunable. A move lands only at an arrival, and the run map has 5 arrivals after the start (`Journey.RunSectorCount` − 1). The cap follows from the map.
- Move weights: one weight per move kind, default 1 each, like the relay lockdown kinds (requirement 952).

**Test.** Game test `story-moves` (sketch, from `pursuit-scout`):

```
newgame
wait 8
pu_set Enabled true
story_set Enabled true
story_set NotorietyPerMove 80
pu_set ScoutChance 0
heat 85                  # a real gain: notoriety 85
expect story_moves == 1
story_move scout         # force the kind of the planned move
sectorindex 2            # or a real jump, as in journey-line
stage
wait 2
expect pu_scouts == 1    # ScoutChance is 0, so the move made the scout
```

`story_moves` and `story_move` are new. `heat` adds a real gain, so notoriety follows (`Run.AddHeat`).

**Player text:**

- When a move is planned (Intel 0): chat line "The Director moves against you. Something waits ahead."
- Heat panel tooltip: "Next move at notoriety 160 (now 132)."
- Run log after the beat (requirement 731): "The Director sent a scout. Intel did not see it."

**Co-op.** Notoriety is sim state, the threshold check runs in the sim tick, the move kind comes from a `FastRand` seeded by the galaxy seed and the move count. The forced roll runs where the beat rolls now (sim tick and stage hook). The run state saves the planned move, and the integrity hash includes it.

**Risks.**

- Time heat is 62 % of real heat [play], so in real play the clock is mostly a time clock, not a "how loud" clock. That is still in the spirit of pillar 2203, but the Director then reads "slow" more than "loud".
- At heat 100 notoriety stops. A long stay at the top gets Strike waves, but no more moves. That is fine: the Strike is the pressure there.
- A heat cut and its re-climb add notoriety again. A pay-off (−40 heat) brings the next move about half a step sooner. Show it in the heat panel tooltip, or players read it as a hidden rule (pillar 2211).

### 13.3 Assets from relay lockdown marks

**What.** One new mark kind next to RELAY CLOSED, RELAY TOLL and PIRATE RELAY: LISTENING POST. It uses the mark roll, the tag, the tooltip and the chat line of requirements 951 to 953. Its effect: when the lockdown line passes the marked system and the players never entered it, the post reports. Heat + `ScoutReportHeat` (15, the same act as a scout report) at the next arrival, with a chat line. If the players enter the system, the post is a target (a rules spawn) that they can destroy before they leave.

**Why this one.** It is the cheapest asset that makes the route choice tense: it needs the mark (exists), the line (exists) and one spawn.

**Tunables:** `Relays.PostWeight` (1, the same weight as the other kinds, requirement 952). The heat is `Pursuit.ScoutReportHeat`, so the two reports stay equal.

**Test.** Game test `relays-post` (sketch, from `relays-map` and `journey-line`): force a LISTENING POST mark on a system of the next band, jump to another system of that band and then on, and expect heat + 15 at the arrival and the chat line. A second case: enter the marked system, destroy the post, jump on, expect no report.

**Player text:**

- Map tag: "LISTENING POST". Tooltip: "A corporate post. Destroy it, or it reports when you pass it by: heat +15."
- Jump dialog line: "You leave the listening post at Kepler behind. It reports: heat +15 on arrival."
- Report: "The post at Kepler reported your route: heat +15."

**Co-op.** The mark and the report are sim state, as the relay marks are (requirement 960). The dialog line is UI only and reads sim state.

**Risks.**

- Requirement 951 allows one mark at a time. With posts in the same budget, relay lockdowns get rarer. Count posts apart, or accept fewer lockdowns.
- Pillar 2212: one more tag on the map. It uses the same tag style, so it reads like the others.

### 13.4 What stays later

Leads, the final move, favors, tips, the sweep, the Intel item and the reroll. Each one is L work or needs a new gamble state. Build them only after 13.1 to 13.3 show in a playtest that players notice the Director and change their route for it. No run has reached the Buyer yet in the pulled telemetry (8 real runs, the furthest reached sector 3 of 8 on the old map) [play], so a final move has no play evidence at all.
