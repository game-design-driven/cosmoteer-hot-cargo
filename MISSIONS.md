# Hot Cargo missions

Mission spawners can name the mod's own ship designs like vanilla ships (spec 76): `Ship = hc_<design>`, or `ShipCriteria { UseLocalFactionWeights = true; Tags = [hc_<design>] }` for the local faction's copy. A name that no built-in ship has is a content error at load.

`spec/24-mechanics-missions.md` holds the numbered requirements. This file describes how each mission plays. The catalog tables below are generated from `mod/content/` (`python3 tools/gen-catalog-docs.py`). The `Mechanics` section of `tunables.rules` holds the live numbers.

## Catalog

<!-- BEGIN GENERATED: missions-catalog — tools/gen-catalog-docs.py (do not edit by hand) -->
### Board missions

| Mission | ID | Offer | Pay | Contract terms |
|---|---|---|---|---|
| Blind Courier | `blind_courier` | Stations (trade station), 50% | 2× money, 2× fame, 2× rep | trail 0.5 |
| Claim Jumpers | `claim_jumpers` | Stations (trade station), 50% (`Mechanics.MiningGuardChance`) | 2× money, 3× fame, 2× rep | free, rival `ore_claims`, informant 5% |
| Convoy Duty | `convoy` | Stations (trade station), 50% | 2× money, 2× fame, 2× rep, escort heat cut | trail 0.5 |
| Discreet Bounty | `shady_bounty` | Bounties (trade station), 50% (`Missions.ShadyOfferChance`) | 2× (`Missions.ShadyRewardFactor`) money, 1× fame | fee 0.5, heat +4 |
| Drone Siege | `drone_siege` | Stations (trade station), 50% (`Mechanics.DroneSiegeChance`) | 2× money, 3× fame, 2× rep | free |
| Joint Strike | `joint_strike` | Faction wars (trade station), 50% | 2× money, 2× fame, 3× rep | free, heat +5 |
| Listening Post | `listening_post` | Stations (trade station), 50% (`Mechanics.ListeningPostChance`) | 2× money, 3× fame, 2× rep | free, heat +3, informant 10% |
| Mining Escort | `mining_escort` | Stations (trade station), 50% (`Mechanics.MiningEscortChance`) | 2× money, 3× fame, 2× rep | free, trail 0.5, rival `ore_claims`, informant 5% |
| Prototype Retrieval | `prototype` | Bounties (trade station), 50% (`Mechanics.PrototypeChance`) | 2× money, 2× fame | fee 0.3, heat +5, informant 10% |
| Repossession | `repossession` | Bounties (trade station), 50% (`Mechanics.CaptureChance`) | 2× money, 2× fame | fee 0.4, heat +4, rival `salvage_rights`, informant 10% |
| Rumoured Stash | `rumoured_stash` | Bounties (trade station), 50% (`Stash.OfferChance`) | — | fee 0.2, heat +2 |
| Salvage Rights | `salvage_rights` | Stations (trade station), 50% (`Mechanics.TowChance`) | 1.25× money, 1× fame, 2× rep | free, rival `salvage_rights` |
| Storm Survey | `survey` | Stations (trade station), 50% (`Mechanics.SurveyChance`) | 1.25× money, 1× fame, 1× rep | free, trail 0.5 |
| Sunside Ore | `sun_mining` | Deliveries (trade station), 50% (`Mechanics.SunMiningChance`) | 1.25× money, 1× fame, 1× rep | free, rival `ore_claims`, informant 5% |

### World archetype missions

| Mission | ID | Offer | Pay | Contract terms |
|---|---|---|---|---|
| Close the Pass | `close_pass` | Faction wars (trade station), 60%, `hc_mining_belt` | 2× money, 2× fame, 3× rep | free, heat +6, informant 10% |
| Hold the Pass | `hold_pass` | Faction wars (trade station), 75%, `hc_mining_belt` | 2× money, 2× fame, 3× rep | free, heat +6, informant 10% |
| Raid the Lair | `lair_raid` | Bounties (trade station), 100%, `hc_deep_space` | 2.5× money, 2× fame, 3× rep | free, heat +4, informant 20% |
| Sundive | `sundive` | Exploration (trade station), 80%, `hc_solar_zone` | 3× money, 1.5× fame, 2× rep | fee 0.3, heat +2, trail 0.5, informant 5% |

### Debt and special board slots

| Mission | ID | Offer | Pay | Contract terms |
|---|---|---|---|---|
| Collect a Debt | `debt_collect` | Bounties (slot `Debt.Collect`) | 1.5× (`Debt.CollectRewardFactor`) money, 1× fame | free, heat +2 |

### Event, station-visit, and slot missions

| Mission | ID | Offer | Pay | Contract terms |
|---|---|---|---|---|
| Bounty Hunters | `bounty_hunters` | From event outcome | 1× money | free, trail 0 |
| Courier Job | `courier` | Station visit (Deliveries, 50% (`Events.CourierChance`)) | 1.25× money, 1× fame | free, heat +3, trail 0.5, informant 15% |
| Deliver the tech to the Buyer | `buyer` | Slot `Journey.Buyer` | — | default |
| Freighter Under Fire | `freighter_siege` | From event outcome | 2× money, 2× fame, 2× rep | free, trail 0 |
| Mayday | `mayday` | Slot `Mayday.Distress` | 2× (`Missions.MaydayMoneyFactor`) money, 2× (`Missions.MaydayFameFactor`) fame | free, trail 0 |
| Off the Books | `off_books` | Slot `OffBooks.Meet` | — | free, trail 0 |
| Rescue Tow | `rescue_tow` | Slot `Rescue.Tow` | — | free, trail 0 |
| Rival Crew | `rivals` | From event outcome | 1× money | free, trail 0 |
| Rival Crew | `rivals_return` | From event outcome | 1.5× money | free, trail 0 |
| Tow Job | `tow_job` | From event outcome | 1× money, 1× fame, 2× rep | free, trail 0 |
<!-- END GENERATED: missions-catalog -->

## Escorts

Spec 64 (requirements 1850 to 1855, 1881 to 1886). Every escort (Convoy Duty, the chain escort stages, the Mining Escort and the Blind Courier) waits for the players before it leaves. After the accept, the escorted ship flies to your nearest ship and stops close (`Missions.EscortMeetGap`, 300 from your hull). It goes at most `EscortMeetRange` (3,000) from where it started; past that, fly to it. The map ring and the objective line show where it is. When your hull is within `EscortHailGap` (800), it hails you: "Ready to leave?". Click **Ready. Lead the way.** in its comms, and it starts its route from there. **Not yet** closes the window. It never leaves by itself: it hails again every 60 s while you stay close, and you can always call it. In co-op, "Ready" is a shared choice, so every player sees it and can vote.

On the way, stay close. The escort flies at the pace of your nearest ship, at most `EscortPaceGap` (260) ahead of it, and moves only while one of your ships is within `EscortGuardRadius` (400, the sight of a small control room) of it; alone, it stops and waits, and it goes on when one of your ships is within 260 again. A miner also stops mining. While it is alone, a red ring follows it, its objective line counts down ("<escort> alone: lost in 3:12"), and a banner warns you when the clock starts and with a minute left. Leave it alone for `EscortRaidSeconds` (60 s) and raiders jump in on it. When the clock runs out (4 minutes, the Mining Escort 5), raiders take it, and the mission fails. Come back in range and the clock starts over.

**Blind Courier** (requirements 1890 to 1896). Raiders burned out a courier's navigation core, and it can only follow a transponder. After "Ready" it follows your nearest ship, 250 behind its hull, and stops when you stop. Lead it to the jump point; the map ring shows where. The jump point is the one whose direct route passes the most trouble (hostile ships, stations, nebulae), and the offer hints at it ("Traffic control flags raider activity along the direct route."), so lead the courier around. Raiders jump in ahead of it once, halfway, and it has no weapons, shields or armor. It has 3 minutes alone before raiders take it. The pay waits at a station.

## Mayday

Spec 24 (requirements 2430 to 2434). Sometimes a distress call comes after you arrive in a system: "Mayday! <ship> is under attack". It is a real fight, about 2 km from your ships: a civilian ship and the raiders on it, under a red ring. The mission enters your log by itself. The victim flies toward you. Kill every attacker while it lives, and its station pays you. If it dies, or you leave the system, the mission fails, and nothing else happens.

## Mechanics missions

These missions use the game's own systems: building, tractor beams, mining, crew, surrender, sensors and careful targeting. Each one shows up in half of the systems (`Mechanics.<Name>Chance`, 50 %; BALANCE.md, finding 10). The Mining Escort also needs an asteroid field without pirates or platforms. Rewards use the vanilla tier tables, so the pay rises with the sector tier. See the generated Catalog tables above for exact offers, pay multiples, and contract terms.

The contract terms are `HotCargoContract` entries in each mission's rewards (the economy area reads them). The fee is in units of a standard mission's pay at the mission's tier.

### Drone Siege
Drones attack a faction listening post in open space. Hold the post for five minutes. The clock runs only while one of your ships is within 1,500 of the post. Any crewed ship counts, and so does a drone with a Computer. The offer text says so. So the clever answer is a cheap gun platform: use **Build New Ship** next to the post, add a reactor, guns and a crew, and fly on. Waves come every 35 s while the post is guarded. They are tier-1 to tier-3 combat ships, the smallest built-in ships. If the post dies, the mission fails. A 25-minute cap stops the offer from lasting forever.

### Prototype Retrieval
A pirate ship carries a Prototype Core on its outer hull. The core is a 2×2 part with 8,000 health. Fight with care and target the reactors, bridge or crew instead. The core is a real part. Cut it off and it floats as a piece of debris; salvage the core part with a salvage beam or your crew, and a Prototype Core item drops loose, every time. Pick it up like any cargo. Or beat the ship until it offers surrender, and accept: it jettisons the core as the same loose item. You cannot build the core yourself. Then hand the core to the broker in the station's comms. You can ask for more money, and the broker sells your hull number to the corporation (heat). If the core part is destroyed, or the loose core is gone before you take it, the mission fails. When the ship breaks apart, the mission follows the core to its new piece.

### Sunside Ore
A seam of Helion Ore asteroids sits 2,000 to 3,300 from a single sun, inside the sun's heat zone. Mine the ore with mining lasers. Then sell 30 to 45 units to the station within 30 minutes (vanilla DeliverResources). Each unit needs a storage slot (5 to a tile), so bring storage room. The heat damages parts, so keep moving. Systems with a binary sun or no sun get no offer. A doodad tagged `sun` can host the seam.

### Salvage Rights
A crewless freighter drifts 3,000 to 4,500 from a station. Bring its hull within 800 of the station's hull within 25 minutes. Tractor beams work best. Your crew can also claim the wreck and fly it, if its engines still work. If the hulk is destroyed or salvaged to nothing, the mission fails.

### Repossession
A stolen freighter flies with one or two escorts. Take it intact. Beat it until it offers surrender and accept, or kill its crew and move your own crew aboard to claim it. Then bring it alongside the station and hail the bank: they take it once your crew are off. A surrendered freighter stays in the system and its crew fly it to the station. If the freighter is destroyed, the mission fails. A wreck that nobody claims yet does not fail the mission.

### Storm Survey
Three markers sit inside clouds or storms (gas clouds, electron clouds or ion storms). Hold a ship with a working sensor array within 400 of each marker for 15 s. Ion storms and electron clouds are the danger. A system without any of them offers no survey.

### Claim Jumpers
An ore barge, the Ore Tender (the Mining Escort's miner), works a claim at the edge of an asteroid field without pirates. It mines the field's ore only while a ship of yours is within 1,500 of it; alone, it waits. Its goal is ore in its hold: its free room, at most 60 units (about 2 minutes of hyperium, 30 s of iron). Raiders one tier below the sector jump in close to the barge in three waves, at 5 %, 40 % and 75 % of the goal, and go for the barge, like convoy raiders go for the freighter. They turn on your ship only when it is right in their path, so kill them before they wreck it. When the ore is in, the waves that are left come at once, and the job is done when every raider is dead. If the barge dies, the mission fails. The Mining Escort takes a miner to a field and back; Claim Jumpers guards one that already works its claim.

### Listening Post
A faction listening post hides in a gas cloud, 4,000 to 5,000 from a hostile base. Its scout follows you. Take it anywhere within 3,500 of the base. Then click **Start the scan here** in the mission panel. The base sends four waves, one every 45 s, from its side. Before each wave you can click **Intensive scan**, at most twice. Each click gives the next wave one more ship and one more tier, and gives the pay +25 %. If the scout dies, the mission fails.

### Mining Escort
Spec 64 (requirements 1860 to 1870). A civilian miner, the Ore Tender (two mining lasers, a collector beam, two storage bays, 12 crew, in the paint of the station's faction), waits at the station. It meets you and asks "Ready to leave?" like every escort. Then it flies to the nearest asteroid field without pirates or platforms and mines the field's most common ore with its lasers. Its hold sets the goal, at most 35 units: about 2.5 to 3 minutes of mining alone. You can help: its collector beam and crew take in loose ore of that type within 1,500 of its hull, also on its way to the field, so drop your own ore next to it. Raiders come in two waves, at a quarter and at about two thirds of the goal. With a full hold it flies back to the station. When it docks, the pay waits at the station. If the miner dies, the mission fails. Claim Jumpers uses the same miner for a claim that you guard in place.

### Leave early (Drone Siege, Claim Jumpers, Listening Post)
After the first wave interval (Claim Jumpers: after the first wave), the mission panel shows **End the job now: get X of Y credits**. A click on it does not end the job: it opens a dialog with the exact money and fame. Only **End the job** ends it; **Keep at it** closes the dialog. The pay of Drone Siege and Listening Post is one share for each whole wave interval you survived, times the intensive-scan factor: 2 of 4 waves pay half. The pay of Claim Jumpers is the share of the ore goal in the barge's hold. Fame scales the same way, but without the intensive-scan factor. You collect the reward at the station as usual.

### Orders from the mission panel
The Listening Post order lines start with **[Click]**. A click sends a multiplayer input (`HotCargoHoldOutOrder`), so all co-op players see the same result. The game checks each order again when it runs. For example, the scan does not start when the scout is out of range. Leave early goes through its dialog and its own input (`HotCargoLeaveEarly`). A click on any other mission line shows where the mission is.

## Missions left behind

Spec 78 (requirements 2700 to 2709). The run moves forward. When you jump to the next band of the run map, every mission whose systems are now behind the lockdown line leaves your log. The ENGAGE dialog counts them first. A chat line names each one.
- **Finished, not paid** (only "collect your pay" left): the chat line names the deal. The first station of the client faction that one of your ships comes near (3,000) in a later system decides once: 65 % to 85 % chance to pay 50 % to 80 % of the money, more with better reputation and less with heat. Its line says what it paid, or that it has no record. Fame and reputation do not come late.
- **A guard job** (Convoy Duty, the Blind Courier, the Mining Escort, Drone Siege, Claim Jumpers, Listening Post, Hold the Pass, a station under siege): two minutes later the news comes: the job went bad, and the client blames you (−1 mission of reputation). If the client is the corporation's ally or rival, the other one likes you more.
- **Another client job:** two minutes later, the client marks you as unreliable (−0.25 mission of reputation).
- **No client faction**, or a chain stage: the mission only ends. A chain uses its own "abandoned" result.

The Rumoured Stash has no station step: what you find is the pay. A found stash is a dark cache ship with processors in its hold (and sometimes a tech case floating beside it): wreck or salvage it and tractor in what drops. The mission itself pays fame only, and a paid rumour pays nothing back. The Sundive client takes the recorder in the station's comms before it pays.

## Debt missions

Spec 55 (requirements 1420 to 1422). They exist only while the players owe a faction (section 55). See `Collect a Debt` in the Catalog above.

Any mission of the lender's faction pays off the debt instead of money with chance `Debt.MissionPayoffChance` (35 %). Its money line shows it.
