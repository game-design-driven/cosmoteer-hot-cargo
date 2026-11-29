# Quests from The Witcher 3 and Cyberpunk 2077: a brainstorm

Status: brainstorm, not a spec. Nothing here is a requirement. Numbers are examples to show scale.

The goal: find quests in The Witcher 3 and Cyberpunk 2077 that people remember, and translate their flow, twist or moral choice into Hot Cargo missions and chains. Each quest gets its own name and story. We copy the shape of the quest, never its names, characters or text.

## 1. How to read this

- Section 2 says what makes these quests work, and what Hot Cargo changes about them. Section 2.5 says what playtests and telemetry show.
- Section 3 ranks every idea in one table.
- Section 4 is the long list: every idea in a few lines.
- Section 5 is the deep dives: the best ideas, step by step, with a flow diagram.
- Section 6 lists the building blocks that several quests share. Build a block once, and several quests become cheap.
- Section 6.1 maps every quest to the code that it reuses. Section 6.2 lists the overlaps with other docs and specs.
- Section 7 is the suggested order. Section 8 lists the open questions.
- Section 9 lists the claims that are not verified, and section 10 the sources.

Claim marks: [code] checked in the code on `main` at `fe980627`; [spec] read in the spec only; [play] from playtest notes or telemetry; [web] from a linked source; [assumed] not checked. The deep dives 5.1 to 5.5 have a grounded first version each.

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

Scores are 1 (low) to 3 (high). **Memorable**: the story, the twist or the choice. **Reuse**: how much of it exists (3 = almost all). **Pillars**: fit with `spec/02-design-pillars.md`. **Co-op**: does it give two players different jobs.

| Rank | Quest | Source | Memorable | Reuse | Pillars | Co-op | Why this rank |
|---|---|---|---|---|---|---|---|
| 1 | The Buyback | Cyberpunk, "The Pickup" | 3 | 3 | 3 | 2 | four real approaches, and every one comes back later |
| 2 | Clean Work | Cyberpunk, gig bonus goals | 2 | 3 | 3 | 2 | one rule adds a "quiet" bonus to many missions that exist |
| 3 | Rogue Ship Bounty | Cyberpunk, cyberpsycho sightings | 2 | 3 | 3 | 2 | the cheapest; it repeats and teaches careful targeting |
| 4 | The Benefactor | Witcher 3, the stranger's deal | 3 | 2 | 3 | 2 | relief now, tension all run; the same block as favors in The Operation |
| 5 | The Missing Family | Witcher 3, "Family Matters" | 3 | 2 | 3 | 1 | the strongest story; no clean ending |
| 6 | Hunter's Contract | Witcher 3, monster contracts | 2 | 2 | 3 | 3 | you learn the enemy, the mirror of enemies that learn |
| 7 | Two Handlers | Cyberpunk, Phantom Liberty's split loyalty | 3 | 2 | 3 | 2 | a betrayal that a callback can bring back |
| 8 | The Vault Job | Witcher 3, the heist in Hearts of Stone | 3 | 1 | 2 | 3 | the best co-op quest, and the most work |
| 9 | Framed | Cyberpunk, "The Heist" | 3 | 2 | 2 | 2 | a setup at a delivery; strong, but heat spikes need care |
| 10 | The Thing in the Hulk | Witcher 3, "The Whispering Hillock" | 3 | 2 | 2 | 1 | a choice whose result lands steps later |
| 11 | The Ring | Cyberpunk "Beat on the Brat", Witcher 3 fist fights | 2 | 3 | 3 | 2 | a duel circuit that reuses the scientist's duel |
| 12 | Runaway Drones | Cyberpunk, "Epistrophy" (the cabs) | 2 | 2 | 3 | 2 | 5 small hunts, each ship with a personality |
| 13 | Wrong Suspect | Witcher 3, "Carnal Sins" | 3 | 1 | 2 | 1 | an investigation where you can accuse the wrong ship |
| 14 | The Recorder Layers | Cyberpunk, braindance in "The Hunt" | 2 | 2 | 3 | 2 | a recorder that you read at 3 places to find a target |
| 15 | Supply Drops | Cyberpunk, Phantom Liberty airdrops | 1 | 2 | 3 | 3 | a world event, not a story |
| 16 | Too Good a Fence | Cyberpunk, "Sweet Dreams" | 2 | 2 | 2 | 1 | a sale that is a trap; risk of a cheap scare |
| 17 | The Puppet | Cyberpunk, "Dream On" | 2 | 1 | 2 | 1 | a client that someone else controls |
| 18 | The Double Cross | Witcher 3, "Count Reuven's Treasure" | 2 | 2 | 2 | 2 | a partner who turns at the payout |
| 19 | The Borrowed Gunship | Cyberpunk, Panam's crew and the tank | 2 | 2 | 2 | 2 | a big ship lent for one fight, and a partner who leaves if you do not wait |

The 10 earlier ideas from the coordinator thread (The Mole, Hot Potato, Boarding Party and others) are in section 4.3, with their nearest source quest.

## 4. The long list

Each entry: the source, what makes it memorable, the Hot Cargo version, what it reuses, and what is new.

### 4.1 From The Witcher 3

**The Missing Family** (source: "Family Matters", the Bloody Baron)
- Memorable: a likable, broken client; a search that slowly shows that the family fled from him; no clean ending.
- Hot Cargo: a station master pays you to find a missing ship. A flight-recorder trail across 2 steps shows that the family fled on purpose. Bring them back, let them go and lie, or tell the truth.
- Reuses: flight recorder (requirement 1144), chain stages, hand-over, Arrival stages. New: a hulk that "talks" (a recorder page). Deep dive 5.5.
- Source check: verified, see 5.5.

**The Benefactor** (source: the stranger's deal in Hearts of Stone)
- Memorable: he gives you what you need now, and the price comes later, in a form you did not expect.
- Hot Cargo: a stranger clears your heat now. Later, at unknown times, he asks three things. Deep dive 5.4.
- Source check: in the source, a third man, Olgierd, sets the three tasks, and the stranger collects. See 5.4.

**The Vault Job** (source: the vault heist in Hearts of Stone)
- Memorable: you recruit a crew, each specialist wants a favor first, and the heist works only when each role does its part.
- Hot Cargo: recruit 3 ships, each with a small favor; then a heist on a corporate vault station with roles. Deep dive 5.8.
- Source check [web]: in "Open Sesame!" the planner needs three things, each its own side quest. For the safe, Geralt picks Quinto (silent, but misses a trap) or Casimir (loud, but the blast kills the trap). At the vault the planner shows that he is Ewald Borsodi, and a crew member can turn ([TheGamer](https://www.thegamer.com/the-witcher-3-open-sesame-quest-guide/), [xgamerss](https://xgamerss.com/article/witcher-3-open-sesame/)). Idea for 5.8: two candidates per role, each with a different style.

**Hunter's Contract** (source: the monster contracts)
- Memorable: investigate, learn the weakness, prepare, fight on your terms.
- Hot Cargo: a bounty on a named raider. Scan its old wrecks to learn its loadout, then pick the fight. Deep dive 5.6.

**The Thing in the Hulk** (source: "The Whispering Hillock")
- Memorable: free a voice in a tree, or kill it. Both choices hurt someone, and you learn how much only later.
- Hot Cargo: a derelict AI core asks you to carry it to a relay. Carry it: relays open for you now, and 2 steps later it takes over a station. Destroy it: a nearby colony loses its protection, and that station closes to you.
- Reuses: abandoned ships (requirements 764, 765), a mission item, a chain Arrival stage. New: a station that changes side.
- Source check [web]: free the spirit and it saves the orphans, then destroys Downwarren; kill it and the Crones take the orphans. The result shows only in a later quest ([Game Rant](https://gamerant.com/witcher-3-should-you-save-or-kill-tree-spirit-whispering-hillock/)). Its choice also decides the ending of "Family Matters": link the two quests (5.5).

**Wrong Suspect** (source: "Carnal Sins")
- Memorable: a murder investigation where the obvious suspect is innocent, and you can accuse them.
- Hot Cargo: ambushes on freighters. Three ships in the system are suspects. Scan each one (sensor array, like Storm Survey) and read their logs. Accuse one: the military station attacks it. If you picked wrong, the real raider strikes again and the station blames you.
- Reuses: sensor scans, Patrol Chatter listen. New: a suspect list, a "guilty" flag on one ship.
- Source check [web]: Reverend Nathaniel is the obvious suspect; the killer is the coroner Hubert Rejk. Kill Nathaniel too early and the quest looks complete, but a confession in the morgue later shows the mistake ([Fextralife](https://thewitcher3.wiki.fextralife.com/Carnal_Sins), [game8](https://game8.co/games/Witcher3/archives/284778)). Keep that shape: a wrong accusation looks like a success until the real raider strikes again.

**The Ring** (source: the fist fight circuit, "Fists of Fury")
- Memorable: a ladder of one-on-one fights, each fighter with a style, and a champion at the top.
- Hot Cargo: a pit station runs ship duels. 3 duels across the run, one per step, each one ship against one. Fight fair, or let a friend shoot, and lose the purse.
- Reuses: the scientist's duel rules (requirements 491 to 493: a champion, interference). New: a purse and a ladder. Cheap.
- Source check [web]: the Fists of Fury quests exist per region (Velen, Novigrad, Skellige, Champion of Champions); only the names were checked, in a GameFAQs walkthrough index. Cyberpunk's "Beat on the Brat" has four district champions, then a title fight where the coach offers money to throw it ([game8](https://game8.co/games/Cyberpunk-2077/archives/Quests-Beat-on-the-Brat)). Idea: the last duel comes with a fence's offer to lose it.

**The Double Cross** (source: "Open Sesame!", the vault of Hearts of Stone; earlier text named "Count Reuven's Treasure")
- Memorable: you help a partner take back a treasure, and at the payout someone turns.
- Source check [web]: "Count Reuven's Treasure" does not fit: Dijkstra hires Geralt to find his stolen gold, and nobody turns at a payout ([Fextralife](https://thewitcher3.wiki.fextralife.com/Count_Reuven's_Treasure)). "Open Sesame!" fits: at the vault the planner shows his real aim, and one crew member sides against Geralt.
- Hot Cargo: a partner ship helps you raid a depot. At the split, it demands all of it, or it sells your route. Fight, pay, or warn the depot crew before the raid.
- Reuses: `ChainDepot`, hire (requirement 579), the betrayal roll of held tech (requirement 576). New: a partner whose side changes.

### 4.2 From Cyberpunk 2077

**The Buyback** (source: "The Pickup")
- Memorable: one job, four approaches: pay with your own money, pay with the corp's tagged chip, warn the gang, or shoot. Each approach changes who your friends are.
- Hot Cargo: a gang took a corp prototype. The corp gives you a credit chip with a hidden tracer. Deep dive 5.1.
- Source check: verified, see 5.1.

**Clean Work** (source: the fixers' gigs and their bonus goals)
- Memorable: the job is simple; the bonus goal makes you play it in another way.
- Hot Cargo: one rule for many missions. Each offer can carry a bonus line: "no kills", "no hunter stage", "no ship lost", "under 5 minutes". Meet it for +30 % pay. Deep dive 5.2.
- Source check: the source bonus is for stealth and is small. See 5.2.

**Rogue Ship Bounty** (source: the cyberpsycho sightings)
- Memorable: take the target alive for a better reward.
- Hot Cargo: a ship whose crew went mad. Disable it for double pay, or destroy it for a little. Deep dive 5.3.
- Source check: verified; the size of the source's extra reward is unclear. See 5.3.

**Two Handlers** (source: Phantom Liberty's split between two handlers)
- Memorable: two allies want opposite things, you must betray one, and the one you betray turns on you.
- Hot Cargo: a defector and a corporate agent both want the same data core. Give it to one. Deep dive 5.7.
- Source check [web]: in "Firestarter" V helps Songbird or Reed. Betray Reed, and he later shoots V on sight ([PC Gamer](https://www.pcgamer.com/cyberpunk-2077-phantom-liberty-songbird-reed-choice/), [game8](https://game8.co/games/Cyberpunk-2077/archives/Should-You-Help-Songbird-or-Reed)).

**Framed** (source: "The Heist")
- Memorable: the client dies in front of you, and you take the blame.
- Source check [web]: not quite. In "The Heist" the victim, Saburo Arasaka, is not the client: his son kills him while V hides, and Takemura then takes V for the killer. The client, Dex, later shoots V ([Lore Fortress](https://www.lorefortress.com/cyberpunk/cyberpunk-2077-story-explained), a fan guide). The Hot Cargo version keeps the shape: a murder you see, and the blame lands on you.
- Hot Cargo: you arrive to deliver to a corporate executive's ship. A third ship destroys it in front of you. Heat jumps, and your cargo is now evidence. Hand it to the corp (heat clears, no pay), sell it to their rivals, or track the real killer ship.
- Reuses: heat, a mission item, careful targeting, the Wanted Broadcast hunters. New: the killer ship with an escape route to a relay.
- Risk: a heat spike that you did not choose. Keep it small, and show the killer ship at once, so the cause is visible.

**Runaway Drones** (source: "Epistrophy", the runaway AI cabs)
- Memorable: one AI, many personalities, each one hidden somewhere and each one acts in its own way.
- Hot Cargo: a shipping company's autopilot drones escaped. One per step. Each drone has one behavior: one flees, one hides in an asteroid field, one rams, one begs, one hides in a current. At the end, reset them, merge them, or set them free.
- Reuses: autonomous ship AI (`spec/45-autonomous-ships.md`), tow, archetype hazards. New: 5 small drone behaviors.
- Source check [web]: seven cabs, one per district. At the core: destroy it (the cabs go free), reset it (they are wiped) or merge them ([GamesRadar](https://www.gamesradar.com/cyberpunk-2077-delamain-epistrophy-core-choice-decision-reward-what-do-you-get/)).

**The Recorder Layers** (source: the braindance in "The Hunt")
- Memorable: you replay a recording and switch layers (sound, heat, view) to find clues no one else sees.
- Hot Cargo: a flight recorder that gives a different clue at each place you read it: in a sun's heat zone, in an ion storm, near a station's scanner. Two clues give the target system ahead; three give the target ship.
- Reuses: flight recorder, item actions (requirement 1111), archetypes. New: a "read here" action that depends on the place. Shares a block with The Operation's leads.
- Source check [web]: the braindance editor has visual, thermal and audio layers. In "The Hunt" the key clue is a sound overhead on the audio layer; no thermal clue is needed ([Dot Esports](https://dotesports.com/cyberpunk/news/cyberpunk-2077-how-to-complete-the-hunt-quest), [PowerPyx](https://www.powerpyx.com/cyberpunk-2077-the-hunt-walkthrough/)).

**Supply Drops** (source: the Phantom Liberty airdrops)
- Memorable: a drop falls, and every gang in the area races for it.
- Hot Cargo: drop pods land in the system. Scavengers and hunters race you for them.
- Reuses: scavengers (`spec/56-scavengers.md`), loose cargo, markers. New: the pod. A world event, not a story quest.
- Source check [web]: Dogtown airdrops come with a plane and red smoke. Four kinds: a gunfight of two gangs over the crate, an ambush after the loot, junk with an angry note, and a guarded crate ([PC Gamer](https://www.pcgamer.com/cyberpunk-2077-phantom-liberty-airdrops-rewards/)). The four kinds map to Hot Cargo: scavengers and pirates fight over it, hunters jump in after, an empty pod, a guarded pod.

**Too Good a Fence** (source: "Sweet Dreams")
- Memorable: a deal that is too good, and you wake up with parts missing.
- Source check [web]: V pays Stefan for a braindance and wakes up in a bathtub in the Scavs' hideout, with no gear. The gear waits in a locker, not cut out of V ([Fextralife](https://cyberpunk2077.wiki.fextralife.com/Sweet_Dreams), [gamepressure](https://www.gamepressure.com/cyberpunk-2077/sweet-dreams/zfe06d)). The Hot Cargo version (2 parts cut off) is our own.
- Hot Cargo: a fence offers 1.6 × tech value. It is a scavenger crew. If you dock, they strip 2 parts of your ship with a cutting beam and run. You see the tells first: no faction, a cutting laser, a ship with empty bays.
- Reuses: Off the Books (requirement 1801), scavenger cutting, the ship cut. New: a hostile scavenger. Risk: a trap with no tell is a cheap scare; the tells must show.

**The Puppet** (source: "Dream On")
- Memorable: you find that someone controls your client, and you choose whether to tell him.
- Source check [web]: the Peralez couple are brainwashed. Elizabeth asks V not to tell Jefferson. Either choice changes little, and the couple then cut contact ([Kotaku](https://kotaku.com/cyberpunk-2077-peralez-quest-jefferson-dream-on-choice-1849787559), [Dot Esports](https://dotesports.com/cyberpunk/news/cyberpunk-2077-dream-on-best-choice-and-outcome-what-should-you-tell-jefferson)). The Hot Cargo version gives each choice a result, which the source does not.
- Hot Cargo: a station chief who protects you sends odd orders. A listen near his couriers shows that the corporation feeds him his ideas. Tell him (his station turns hostile to the corp, and the corp turns on him), or use it (he becomes a sure informant you can feed false routes).
- Reuses: Patrol Chatter listen, chain pages. New: a station that changes side.

**The Borrowed Gunship** (source: Panam's crew and the tank)
- Memorable: a crew lends you a weapon too big for you; their leader asks you to wait, and leaves if you do not.
- Source check: only partly verified. "Riders on the Storm" has a 24-game-hour limit to meet Panam ([PC Gamer](https://www.pcgamer.com/cyberpunk-2077-panam-palmer-romance-riders-on-the-storm/)). That the Basilisk is lent for one fight was not checked (section 9).
- Hot Cargo: a nomad crew lends you a heavy gunship for one fight against a corporate depot. Return it after, or keep it and make enemies. If you start the fight before their signal, they leave.
- Reuses: join (requirement 1361), `ChainDepot`. New: a ship that is yours for one fight.

### 4.3 The earlier ideas

These came from the coordinator thread before the Witcher and Cyberpunk list. Each one has a nearest source.

| Idea | Pitch | Nearest source | Overlap |
|---|---|---|---|
| The Mole | a new crew member leaks your route; find and deal with them | Witcher 3 "Wrong Suspect" pattern | grew into The Infiltrator Director in the Operation brainstorm |
| Hot Potato | a "cursed" crate that doubles heat gain, paid well 3 steps ahead | Cyberpunk, the Relic chip | uses the vault and heat; strong in co-op (pass it between ships) |
| Boarding Party | disable a courier, breach it, grab a data core | Cyberpunk gigs (infiltrate) | covered by The Vault Job; uses the crew breach (`spec/61-crew-breach.md`) |
| Cold Run | escort a ship with a damaged reactor through a sun's heat zone | Witcher 3 escort quests | an escort variant |
| Relay Saboteur | plant a device at a faction relay and hold it | Cyberpunk, sabotage gigs | close to Hold the Pass; the relay lockdown (requirement 950) does the result |
| The Decoy | a cheap hull with your transponder draws the hunters | Cyberpunk, the decoy in "The Heist" | the event Decoy Run (EVENTS.md 26) has the name; needs a fake identity |
| Salvage Rights Dispute | two factions claim one wreck | Witcher 3, the noble feuds | close to the mission Salvage Rights; rename it |
| Smuggler's Ledger | a ledger of names, sell or blackmail across steps | Witcher 3, "Reason of State" | uses chain flags |
| Last Stand Station | evacuate a falling outpost, limited by bunks | Cyberpunk, Phantom Liberty's evacuation | uses Station under attack |
| Ghost Signal | a derelict AI wakes and turns drones on you | Phantom Liberty, the lab hunt | Ghost Signal is already an event name (EVENTS.md 16); merge into The Thing in the Hulk |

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

**Callbacks and the line.** The result comes back as a chain Arrival stage, so it does not use one of the 4 callback slots. Correction: the pirates' help cannot be the memory `SparedPirate` today. Only an accepted surrender records it (requirement 2501). A page that records a memory is the block "Memory from a page" (section 6).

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

### 5.2 Clean Work (rank 2)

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

**Why rank 2.** One small rule changes how many missions play. It is the best value per work in this list. It also fits "move on or burn" (requirement 2201): Quiet rewards a fast, calm job.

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

### 5.3 Rogue Ship Bounty (rank 3)

**Source.** Cyberpunk 2077, the cyberpsycho sightings. A person whose implants broke them attacks everyone. The client asks you to take them alive, which is much harder.

**Hot Cargo version.** A station posts a bounty on a ship whose crew went mad. It attacks everything near it: you, traders, pirates.

**Steps.**
1. Accept at a station. The target shows on the map.
2. Find it. It fights anything near it, so it may already be in a fight.
3. Disable it: destroy its engines, or its reactor, or kill its crew below a share. The crew lives.
4. A station tug comes and tows it (the Rescue Tow of the Rescue Beacon, EVENTS.md 35).

**Outcomes.** Disabled: 2× standard money. Destroyed: 0.5×. You can still salvage the wreck after a kill.

**Reuses.** The surrender check (requirement 567, lost health), Prototype Retrieval's careful targeting, the rescue tug. **New.** The "disabled" check: no working thrusters, or no working reactor. That check is a building block (section 6): Boarding Party, Framed and Two Handlers use it too.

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

### 5.4 The Benefactor (rank 4)

**Source.** The Witcher 3: Hearts of Stone. A polite stranger helps the hero when nothing else can, and later asks for three impossible things. The price was always the point.

**Hot Cargo version.** A plain courier ship with no faction hails you at the worst moment: heat at 90, a Strike wave on the way. "I can make this go away." Accept: heat drops to 20, and the wave turns back. He asks nothing now.

**The three asks.** Over the next steps, at a time you cannot predict, his courier hails again. Each ask is a clear deal (requirement 2206):

1. **Carry this.** A sealed case to a contact ahead. You may not open it. (Courier Job hand-over.)
2. **Do not fight that ship.** A named hunter is in the system. Let it go: no shot at it for 3 minutes. (A new "do not fire" check.)
3. **Give me one.** One tech unit. (`Need { Tech = 1 }`.)

**Refuse an ask:** he takes his price his way. A tech stack goes missing from one vault, with a chat line from him.

**Reuses.** The courier hand-over, callbacks (a new memory kind, `Favor`), tech costs. **New.** The `Favor` memory and the "do not fire" check. The same block is the favors of The Operation brainstorm ([#398](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/398) "docs: brainstorm The Operation, a corporate Director per run"), so it serves both.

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

### 5.6 Hunter's Contract (rank 6)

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

### 5.7 Two Handlers (rank 7)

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
| The agent | heat −40, no money | the defector's friends come for you (like Okafor's Friends, CHAINS.md 3.2) |
| Neither: sell it to a fence | money × 1.5 | both come, one step apart |

**Reuses.** The courier hit, hand-over, the Quiet Defector chain's shape, callbacks. **New.** A memory `Betrayed`, so the callback says "You chose her at <system>."

### 5.8 The Vault Job (rank 8)

**Source.** The Witcher 3: Hearts of Stone, the vault heist. You need a crew. Each specialist asks a favor before they join. During the heist each role must work, or the job fails.

**Hot Cargo version.** A corporate vault station in a system ahead holds 2 tech units. Recruit 3 ships in the systems before it.

**The crew.**

| Role | What it does in the heist | Its favor first | Reuses |
|---|---|---|---|
| The Operator | shuts the station's relay calls for 60 s, so no wave comes | bring her a sensor array part | relays, the outage (requirement 920) |
| The Tug | pulls the vault container clear | escort it past raiders | tow, escorts |
| The Gunship | draws the station's guards away | pay its debt (The Debtor, requirement 1367) | hire |

**The heist.** The roles must happen in order: the Operator cuts the calls, the Gunship pulls the guards, the Tug pulls the vault. A role that fails starts a hunter wave at once. Missing a role: the job is still possible, but loud.

**Co-op.** Each player can lead one role. The best co-op quest in the list.

**Cost.** High. It needs a new station layout and three helper behaviors. Build it after Rogue Ship Bounty's "disabled" check and the escort blocks exist.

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

## 6. Building blocks

Several quests need the same new piece. Build a block once, and every quest that uses it gets cheaper. This is the systematic order.

```mermaid
flowchart LR
  dis["Disabled check: no thrusters or no reactor"] --> rogue[Rogue Ship Bounty]
  dis --> hand[Two Handlers]
  dis --> board[Boarding Party]
  dis --> framed[Framed]
  bonus["Bonus line on an offer"] --> clean[Clean Work]
  favor["Favor memory: a bill that comes due"] --> bene[The Benefactor]
  favor --> op[The Operation: favors]
  hold["Do-not-fire check"] --> bene
  read["Read here: a recorder clue by place"] --> layers[The Recorder Layers]
  read --> family[The Missing Family]
  read --> op2[The Operation: leads]
  trait["Named raider with readable traits"] --> contract[Hunter's Contract]
  trait --> ring[The Ring]
  side["Station that changes side"] --> hulk[The Thing in the Hulk]
  side --> puppet[The Puppet]
  item["New mission items: Credit Chip, data core"] --> buy[The Buyback]
  item --> hand
```

| Block | Size | Quests that use it |
|---|---|---|
| Disabled check | small; next to the surrender check; the part kinds exist (`Tactics/DisableTargeting.cs`) [code] | Rogue Ship Bounty, Two Handlers, Boarding Party, Framed |
| Bonus line | medium; the bonus reward exists (`HotCargoContractBonus`, requirement 102) [code], the goal checks are new | Clean Work, and any mission |
| `Favor` memory kind | small; requirement 2500 allows new kinds | The Benefactor, The Operation |
| Memory from a page | small; an outcome field that calls `Memories.Record` (`Events/Memories.cs`) with the carrier ship [code]. Today only surrender, pay-off, bluff and mayday record. | The Buyback, Two Handlers (`Betrayed`), The Benefactor (`Favor`), Rogue Ship Bounty (`Cured`) |
| Delayed result by flag age | none: `Need { FlagAges }` exists (The Magpies Return) [code] | most "later" results (section 6.1) |
| Item that ejects from a hold | small; one effect | The Buyback, Two Handlers, Courier Run text (requirement 1142) |
| Do-not-fire check | small; the duel's interference check is the pattern (requirement 493) [spec] | The Benefactor, The Ring |
| Read here | medium; the patrol listen is the pattern: a part action, a range, a progress bar, a roll (requirements 1122, 1123) [spec] | The Recorder Layers, The Missing Family, The Operation leads |
| Named raider traits | medium; the habits of spec 67 are the traits [spec] | Hunter's Contract, The Ring |
| Station that changes side | medium | The Thing in the Hulk, The Puppet |
| New mission items | small each (requirement 1100) | The Buyback, Two Handlers |

### 6.1 Reuse map: what exists, what is missing

Each quest against the code on `main` at `fe980627`. Marks: [code] checked in code, [spec] read in the spec only, [assumed] not checked. Size: **rules** means new rules content only; **small**, **medium** and **large** mean new C# code.

| Quest | Exists | Missing | Size |
|---|---|---|---|
| The Buyback | item hand-over with a page (`Events/HandOverObjective.cs`, requirements 1101 to 1103) [code]; an item action with `Contents`, the Sealed Case pattern (requirement 1115) [code]; Tracer Beacon heat (1116) [spec]; a contact that turns hostile (`ContactTurns`, 1118) [code]; recover from a source ship (`SourceShipTag`, 1107) [code]; chain Arrival stages (165) [spec]; `Spawn = CorporatePatrol` [code]; the `apprentice` hire effect (1362) [spec] | the Credit Chip items; an effect that pushes an item out of the contact's hold | rules, and small (1 effect) |
| Clean Work | the completion bonus reward `HotCargoContractBonus` (`Contracts/ContractBonusReward.cs`, requirement 102) [code]; terms on every offer (100) [spec]; the accept time (`duration_s`, TELEMETRY.md) [spec]; the kill hook `OnShipJunked` (`Friendly/Apprentice.cs`) [code] | a goal on the terms, 5 checks, the result line | medium |
| Rogue Ship Bounty | the weapon and thruster part kinds (`Tactics/DisableTargeting.cs`, requirement 46; `VulnerableParts`, 1920) [code]; the rescue tug and its tow (2352) [spec]; the delivery arrival (1877) [code]; mechanics spawn chances (131) [spec]; `HotCargoScaled` (42) [spec] | the disabled check, the objective, a pay factor by result | small to medium |
| The Benefactor | tech costs (`Cost { Tech }`) [code]; flag ages (`Need { FlagAges }`, The Magpies Return) [code]; sectors left (`MinSectorsLeft`, 83) [code]; a page that spawns a mission (`Spawn = TowMission`) [code]; the duel's interference check (493) [spec] | the "do not fire at that ship" check | rules, and small |
| The Missing Family | chain Arrival stages (165) [spec]; recorder recovery (1107, 2381) [code]; a search circle round any tagged ship (`Worlds/FindLairObjective.cs`, `LairTag`) [code]; crew with bunks (`Crew`, 1106) [code]; reputation in result rows (169) [spec] | a yacht and an escort wreck spawn; a free bluff for the daughter | rules, and small |
| Hunter's Contract | habits and group reports: kite, part focus, cloud use (spec 67, `Ai/AiLearn.cs`) [spec]; the sensor notice (1925) [spec]; survey scans (136) [spec] | a fixed report for one named ship; a wreck scan that shows one habit | medium |
| Two Handlers | careful targeting (`CarefulObjective`, `mod/chains/missions.rules`) [code]; hand-over pages [code]; chain result rows by flag (168) [spec] | a memory from a page (`Betrayed`) | rules, and small |
| The Vault Job | the relay outage (920) [spec]; hire (579) [spec]; the Tow Job (`Events/TowObjective.cs`) [code]; escorts (spec 64) [spec] | a vault station, 3 helper behaviors, the role order | large |
| Framed | Wanted Broadcast hunters [code]; careful targeting [code]; mission items [code] | a killer ship that runs to a relay | medium |
| The Thing in the Hulk | hulk kinds (1124) [code]; mission items [code]; chain Arrival stages [spec] | a station that changes side | medium to large |
| The Ring | the duel and its interference rule (491 to 493) [spec] | a purse and a ladder of 3 duels | rules, and small |
| Runaway Drones | autonomous ships (spec 45) [spec]; tow [code] | 5 drone behaviors | medium to large |
| Wrong Suspect | patrol listen (1122, 1123) [spec] | suspects, a guilty flag, a station attack on the accused | medium |
| The Recorder Layers | the listen pattern: a part action, a range, a progress bar, a roll (1122, 1123) [spec]; item actions (1111) [spec] | a read that depends on the place | medium |
| Supply Drops | scavengers (spec 56) [spec]; loose cargo; map markers [code] | the pod | medium |
| Too Good a Fence | Off the Books (1801) [spec]; the scavenger cut (spec 56) [spec] | a hostile scavenger at the meet | medium |
| The Puppet | patrol listen [spec]; chain pages [code] | a station that changes side | medium |
| The Double Cross | `ChainDepot` [code]; hire (579) [spec] | a partner that changes side at the split | medium |
| The Borrowed Gunship | join (1361) [spec]; `ChainDepot` [code] | a ship that leaves after one fight | small to medium |

Three ways to bring a result back later. Pick the cheapest that fits:
1. **An Arrival event with a flag of an age** (`Need { FlagAges = [{ Flag; MinSectors }] }`, The Magpies Return) [code]. Run-wide, rules only. It competes with the normal Arrival roll and its weights.
2. **A chain Arrival stage** (`AfterSectors`, requirement 165) [spec]. Tied to the chain's station: its reputation goes to that station's faction (169).
3. **A callback** (requirement 2503) [code]. A named ship comes back. Rare: 4 per run, each kind once (2505). Today only a surrender, a pay-off, a bluff and a mayday record a memory (`Memories.Record`, requirement 2501) [code]. A page cannot record one yet. That is the block "Memory from a page" below.

### 6.2 Overlaps with other docs and specs

| Doc or spec | Overlap | What a quest must do |
|---|---|---|
| `docs/mission-fidelity.md` ([#423](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/423) "docs(mission-fidelity): status of each gap from the code; expand the open gaps") | The rule: what the text says you carry is a real item; what it says you give, scan or meet is a real action. Its gap 14 proposes a Hunter Recorder item. | Every quest item is a resource (requirement 1100). The Hunter Recorder of gap 14 can serve Hunter's Contract and The Missing Family too. |
| Chains (spec 25, CHAINS.md) | One chain per station (160), the first stage is a station mission (162), Arrival stages (165). | A quest with stages in later systems is a chain. Its first stage is a mission at a station. |
| Callbacks (spec 72) | 4 per run, each memory kind once (2505). | A new kind (`Favor`, `Betrayed`, `Cured`) takes one of the 4 slots when it fires. Prefer flags with ages. |
| Mission items and hand-overs (spec 52) | Item on accept, page cost, lost check, recover from a ship. | The Buyback, Two Handlers and the Benefactor's first ask are hand-overs. |
| Events (spec 22, 40) | Arrival events with flags; every ship in a story hails with its page (2420). | A quest's NPC is a ship that hails, never a popup. |
| Escorts (spec 64) | The meeting, the alone clock, raiders that want the escort. | The Vault Job's tug and any "bring them home" step use escorts. Nothing flies back to a system behind (2557). |
| Friendly encounters (spec 54) | `join`, `apprentice`, `debtor`: a ship joins or follows for a time. | The pirates who help once (The Buyback) and The Borrowed Gunship use these effects. |
| Run map (spec 74) | Systems behind close (2557). A closed system ahead stays reachable, but keeps all heat and hunters wait (2559, 2560). Pay left behind is lost (2567). | A quest target ahead is a route choice. A quest never needs a way back. |
| The Operation ([#398](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/398) "docs: brainstorm The Operation, a corporate Director per run") | Favors: a bill that comes due. | The Benefactor and The Operation share one favor block. |
| Big event pacer (spec 905, 906) | Callbacks, maydays, outages and others share one pacer. | A quest event that is "big" asks the pacer, so two big things do not land at once. |

## 7. Suggested order

1. **Clean Work** and **Rogue Ship Bounty**: small, and they add the bonus line and the disabled check.
2. **The Buyback**: the best quest, and almost all of it exists.
3. **The Benefactor**: adds the `Favor` memory, which The Operation also needs.
4. **The Missing Family** or **Hunter's Contract**: the next story, by taste.
5. **The Vault Job**: last, when the blocks exist.

After the grounding (sections 5.1 to 5.5, 6.1): The Benefactor needs the least new code (one hold-fire check) and can move up, if its pillar check (5.4) holds. The block "Memory from a page" is small and serves 4 quests; build it with the first quest that needs it.

## 8. Open questions

1. **Order.** Start with Clean Work, Rogue Ship Bounty and The Buyback? Or is a story quest first more important to you?
2. **Clean Work.** A bonus on about 1 offer in 3, at +30 % money: right, or too much noise?
3. **Callbacks or Arrival stages.** Quest results come back as chain Arrival stages, so they do not use the 4 callback slots. OK?
4. **The Benefactor's price.** A refused ask takes a tech stack. Too harsh, or right for a deal that took heat from 90 to 20?
5. **Too Good a Fence.** A trap sale with visible tells: keep it, or cut it?
6. **The Vault Job.** Worth its cost as the co-op showpiece?
7. **Names.** Rename the earlier idea "Ghost Signal", which clashes with the event of the same name?
8. **The Benefactor and clear deals.** The source hides the price. Requirement 2206 wants a clear deal. Name the price shape on the page ("three favors; a refusal costs a crate"), as section 5.4 proposes?
9. **The Missing Family's return.** The station is behind after one jump (requirement 2557). Is "hand them to his courier in that system" a fair stand-in for "bring them back"?
10. **Clean Work's size.** The source bonus is about 6 % of a gig. Keep +30 %, which changes how players fly, or go lower?
11. **Memory from a page.** Add one outcome field that records a memory, so quests can feed callbacks? Each new kind takes a callback slot when it fires.
12. **Quest length.** Telemetry shows 60 to 90 minutes in sector 1 and 5 to 20 minutes per mission (section 2.5). Keep every quest to one stage per system?

## 9. Claims not verified

- Source pages were read through web search results and the guide pages that they name. Fandom wiki pages refused a direct fetch (HTTP 402), so the Fandom links come from search results.
- "Count Reuven's Treasure" as the source of The Double Cross: checked, and wrong; see 4.1.
- "The Heist": the details come from fan guides (Lore Fortress), not from CD Projekt Red.
- The Borrowed Gunship: that the Basilisk is lent for one fight, and that Panam leaves when V starts early, is not checked.
- Fists of Fury: the details of the fights were not read; only the quest names.
- Rogue Ship Bounty: the size of the source's extra reward differs between sources.
- Vanilla records who made a wreck (needed for Clean Work's goal Clean): [assumed].
- A ship with an allegiance of its own fights pirates and traders (needed for Rogue Ship Bounty): [assumed].
- Telemetry `gs` is run game seconds: [assumed] from TELEMETRY.md field names; the sector times in 2.5 use it.

## 10. Sources

The Witcher 3: [Wikipedia, Hearts of Stone](https://en.wikipedia.org/wiki/The_Witcher_3:_Wild_Hunt_%E2%80%93_Hearts_of_Stone); [PC Gamer, Family Matters](https://www.pcgamer.com/the-witcher-3-family-matters-best-ending-choices/); [Game Rant, The Whispering Hillock](https://gamerant.com/witcher-3-should-you-save-or-kill-tree-spirit-whispering-hillock/); [TheGamer, Open Sesame](https://www.thegamer.com/the-witcher-3-open-sesame-quest-guide/); [xgamerss, Open Sesame](https://xgamerss.com/article/witcher-3-open-sesame/); [Fextralife, Carnal Sins](https://thewitcher3.wiki.fextralife.com/Carnal_Sins); [Fextralife, Count Reuven's Treasure](https://thewitcher3.wiki.fextralife.com/Count_Reuven's_Treasure); [Prima Games, contracts](https://primagames.com/news/witcher-3-wild-hunt-contracts-guide-kill-monsters).

Cyberpunk 2077: [Fextralife, The Pickup](https://cyberpunk2077.wiki.fextralife.com/The_Pickup); [TheGamer, The Pickup](https://www.thegamer.com/cyberpunk-2077-the-pickup-all-branches-choices/); [Fextralife, Breaking News](https://cyberpunk2077.wiki.fextralife.com/Breaking_News); [PowerPyx, Psycho Killer](https://www.powerpyx.com/cyberpunk-2077-psycho-killer-walkthrough/); [GamesRadar, Delamain](https://www.gamesradar.com/cyberpunk-2077-delamain-epistrophy-core-choice-decision-reward-what-do-you-get/); [Dot Esports, The Hunt](https://dotesports.com/cyberpunk/news/cyberpunk-2077-how-to-complete-the-hunt-quest); [Fextralife, Sweet Dreams](https://cyberpunk2077.wiki.fextralife.com/Sweet_Dreams); [Kotaku, Dream On](https://kotaku.com/cyberpunk-2077-peralez-quest-jefferson-dream-on-choice-1849787559); [PC Gamer, Songbird or Reed](https://www.pcgamer.com/cyberpunk-2077-phantom-liberty-songbird-reed-choice/); [PC Gamer, airdrops](https://www.pcgamer.com/cyberpunk-2077-phantom-liberty-airdrops-rewards/); [PC Gamer, Panam](https://www.pcgamer.com/cyberpunk-2077-panam-palmer-romance-riders-on-the-storm/); [game8, Beat on the Brat](https://game8.co/games/Cyberpunk-2077/archives/Quests-Beat-on-the-Brat); [Lore Fortress, The Heist](https://www.lorefortress.com/cyberpunk/cyberpunk-2077-story-explained).
