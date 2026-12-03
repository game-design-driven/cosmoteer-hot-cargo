using System.Globalization;
using Cosmoteer;
using Cosmoteer.Bullets;
using Cosmoteer.Bullets.Hits;
using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Nebulas;
using Cosmoteer.Ships;
using Cosmoteer.Ships.AI.StrategyModules;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.HitEffects;
using Halfling.Geometry;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Hunters;
using HotCargo.Tactics;

namespace HotCargo.Ai;

/// <summary>Autotest commands and fields for the Ai area (spec 193-202, 1531).</summary>
internal static class AiAutotest
{
    static ObjectID? _trader;

    internal static void Register()
    {
        foreach (string name in AiArea.EventNames) Autotest.Fields[$"ai_{name}"] = () => TacticsLog.Count(name);
        // Spec 196: hunters that the local player has on radar but cannot see (a radar blip only).
        Autotest.Fields["ai_blips"] = () => HunterSpawner.Hunters(Sim()).Count(h =>
            h.IsWithinRadarOfPlayer(Sim().RequireGame().LocalPlayerIndex) && !h.IsWithinSightOfPlayer(Sim().RequireGame().LocalPlayerIndex));
        Autotest.Fields["ai_calling"] = () => Sim().Ships.Count(s => s.AI?.GetStrategyModule<CallStrategy>() is { Calling: true });
        // Spec 1300: the longest running call, in seconds (0 with no call).
        Autotest.Fields["ai_call_seconds"] = () => Sim().Ships.Select(s => s.AI?.GetStrategyModule<CallStrategy>()).OfType<CallStrategy>().Where(m => m.Calling).Select(m => (double)m.CallSeconds).DefaultIfEmpty(0).Max();
        PersonalityAutotest.Register();
        RegisterTraderFlee();
        Autotest.Fields["ai_fleeing"] = () => Sim().Ships.Count(s => s.AI?.GetStrategyModule<FleeStrategy>() is { Fleeing: true });

        // aiset <TacticsTunables field> <value>: sets one tactics tunable for this run. Test only.
        Autotest.Commands["aiset"] = arg =>
        {
            Autotest.SetField(Autotest.RequireRun().T.Tactics, arg);
            PersonalityStrategy.ForgetTraits(Sim());
        };
        // stageset <stage> <StageResponse field> <value>: sets one field of a hunter stage response for this run. Test only.
        Autotest.Commands["stageset"] = arg =>
        {
            int space = arg.IndexOf(' ');
            if (space < 0) throw new InvalidOperationException("stageset needs: stage field value");
            string stage = arg[..space];
            var response = Autotest.RequireRun().T.Hunters.Stages.FirstOrDefault(s => s.Name == stage)
                ?? throw new InvalidOperationException($"no hunter stage '{stage}'");
            Autotest.SetField(response, arg[(space + 1)..]);
        };
        // sectorindex <n>: test only. The sector index and the run's step (spec 2555) both become n, as in sector n of the run.
        Autotest.Commands["sectorindex"] = arg =>
        {
            var run = Autotest.RequireRun();
            run.State.SectorIndex = int.Parse(arg, CultureInfo.InvariantCulture);
            run.TestStep = run.State.SectorIndex;
        };
        // spawnstage <stage>: starts the hunter response of one stage without heat. Test only.
        Autotest.Commands["spawnstage"] = arg =>
        {
            var run = Autotest.RequireRun();
            HunterSpawner.StartStage(run, run.Game.Sim, arg);
        };
        // disarmhunter <index>: destroys every weapon part of hunter <index> (by ID). Test only.
        Autotest.Commands["disarmhunter"] = arg =>
        {
            var ship = HunterAt(arg);
            foreach (var part in ship.Weapons.Select(w => w.Part).OfType<Cosmoteer.Ships.Parts.Part>().Distinct().ToList()) part.Health = 0;
            Log.Info($"AUTOTEST disarmed {ship.Metadata.PlainShipName}: offensive weapons left={AiGate.HasOffensiveWeapons(ship)}");
        };
        // Hyperium in loose nuggets in the system, and hunters with held fuel (spec 192).
        Autotest.Fields["fuelnuggets"] = () => Sim().Nuggets.Where(n => n.ResourceType == GameApp.Rules.FtlFuelResource).Sum(n => n.Quantity);
        Autotest.Fields["heldfuel"] = () => Autotest.RequireRun().State.Hunters.HeldFuel.Sum(h => h.Amount);
        // killhunter <index>|held: destroys every part of a hunter. "held" picks the first hunter with held fuel, else hunter 0. Test only.
        Autotest.Commands["killhunter"] = arg =>
        {
            var held = Autotest.RequireRun().State.Hunters.HeldFuel;
            var ship = arg == "held"
                ? HunterSpawner.Hunters(Sim()).FirstOrDefault(h => held.Any(f => f.Ship == h.UniqueID)) ?? HunterAt("0")
                : HunterAt(arg);
            Log.Info($"AUTOTEST killing {ship.Metadata.PlainShipName}");
            foreach (var part in ship.Parts.ToList()) part.Health = 0;
        };
        // damagehunter <index> <fraction>: sets every part of one hunter to this fraction of its health. Test only.
        Autotest.Commands["damagehunter"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) throw new InvalidOperationException("damagehunter needs: index fraction");
            var ship = HunterAt(parts[0]);
            float fraction = float.Parse(parts[1], CultureInfo.InvariantCulture);
            foreach (var part in ship.Parts.ToList()) part.Health = Math.Max(1, (int)(part.Rules.MaxHealth * fraction));
        };
        // disrupt disruptor|emp: hits the first calling ship with a real disruptor bolt or EMP missile effect from the first human ship. Test only.
        Autotest.Commands["disrupt"] = arg =>
        {
            var sim = Sim();
            var target = sim.Ships.FirstOrDefault(s => s.AI?.GetStrategyModule<CallStrategy>() is { Calling: true })
                ?? throw new InvalidOperationException("no ship is calling");
            Hit(sim, target, arg switch
            {
                "disruptor" => ("cosmoteer.disruptor_bolt", typeof(BulletPenetratingHitRules)),
                "emp" => ("cosmoteer.missile_emp", typeof(BulletSimpleHitRules)),
                _ => throw new InvalidOperationException("disrupt needs: disruptor|emp"),
            });
        };
        // hunternear <index>|all <distance>: moves hunter <index>, or every hunter, to this distance from the first human ship. Test only.
        Autotest.Commands["hunternear"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) throw new InvalidOperationException("hunternear needs: index|all distance");
            var player = Tech.TechAutotest.PlayerShip();
            float d = float.Parse(parts[1], CultureInfo.InvariantCulture);
            foreach (var ship in parts[0] == "all" ? HunterSpawner.Hunters(Sim()).OrderBy(h => h.UniqueID).ToList() : [HunterAt(parts[0])])
                Autotest.Teleport(ship, Autotest.ClearSpotNear(Sim(), player.WorldCenter, d, ship.WorldBoundingRadius));
        };
        // storm <index>|all: puts an ion storm around hunter <index>, or around every hunter. Test only.
        Autotest.Commands["storm"] = arg =>
        {
            var sim = Sim();
            var storm = new ID<NebulaTypeRules>("ion_storm");
            foreach (var ship in arg.Trim() == "all" ? HunterSpawner.Hunters(sim).ToList() : [HunterAt(arg)])
            {
                for (float x = -1500f; x <= 1500f; x += 250f)
                    for (float y = -1500f; y <= 1500f; y += 250f)
                        sim.Nebulas[sim.Nebulas.GetCoordUnderWorldPoint(ship.DetWorldCenter + new Vector2(x, y))] = storm;
                Log.Info($"AUTOTEST storm around {ship.Metadata.PlainShipName}: in storm={AiGate.InStorm(ship, Autotest.RequireRun().T.Tactics)}");
            }
        };
    }

    static SimRoot Sim() => Autotest.RequireRun().Game.Sim;

    /// <summary>
    /// Live hunter by index in ID order. A negative index counts from the end: -1 is the last hunter in ID order.
    /// Object IDs are random (ObjectID.NewRandom), so the order is stable but it is not the spawn order.
    /// </summary>
    static Ship HunterAt(string arg)
    {
        int index = int.Parse(arg, CultureInfo.InvariantCulture);
        var hunters = HunterSpawner.Hunters(Sim()).OrderBy(h => h.UniqueID).ToList();
        int i = index < 0 ? hunters.Count + index : index;
        if (i < 0 || i >= hunters.Count) throw new InvalidOperationException($"no hunter {index}; {hunters.Count} live");
        return hunters[i];
    }

    /// <summary>Runs the operational hit effects of a vanilla shot on a part of the target, as a real hit would.</summary>
    static void Hit(SimRoot sim, Ship target, (string Bullet, Type HitType) shot)
    {
        var source = SimQueries.FirstHumanShip(sim) ?? throw new InvalidOperationException("no human ship");
        var bullet = GameApp.Rules.GetBulletRules(new ID<BulletRules>(shot.Bullet));
        var hitRules = bullet.Components.FirstOrDefault(c => c.GetType() == shot.HitType)
            ?? throw new InvalidOperationException($"{shot.Bullet} has no {shot.HitType.Name}");
        var effects = (hitRules switch
        {
            BulletPenetratingHitRules penetrating => penetrating.HitOperational,
            BulletSimpleHitRules simple => simple.HitOperational,
            _ => null,
        })?.HitEffects ?? throw new InvalidOperationException($"{shot.Bullet} has no operational hit effects");
        // A part with battery storage, so the EMP area drain finds something to drain next to the hit point.
        var battery = new ID<Cosmoteer.Resources.ResourceRules>("battery");
        var part = target.Parts.FirstOrDefault(pt => Cosmoteer.Ships.Parts.Resources.BaseResourceStorage.GetAllSimpleStoragesOfTypeOnPart(battery, pt).Any())
                   ?? target.Parts.First();
        using var p = HitEffectParams.Alloc(sim, part.DetWorldCenter);
        p.SourceShip = source;
        p.SourcePlayerIndex = source.Metadata.PlayerIndex;
        p.TargetShip = target;
        p.HitShip = target;
        p.HitPart = part;
        p.EffectScale = 1f;
        effects.DoEffect(p);
        Log.Info($"AUTOTEST {shot.Bullet} hit {target.Metadata.PlainShipName} at {part.Rules.ID}");
    }

    /// <summary>Autotest commands and fields of spec 1531. Single player only: they move ships from a GUI frame.</summary>
    static void RegisterTraderFlee()
    {
        // ai_trader_want: picks the trade ship nearest to the player and makes its faction want the player, so it flees from them.
        Autotest.Commands["ai_trader_want"] = _ =>
        {
            var me = Player();
            var trader = me.Sim!.Ships.Where(s => s.AI?.GetStrategyModule<AIFleeFromEnemiesModule>() is not null)
                .OrderBy(s => s.DetWorldCenter.DistanceSquaredTo(me.DetWorldCenter)).ThenBy(s => s.UniqueID).FirstOrDefault()
                ?? throw new InvalidOperationException("no trade ship in this system");
            _trader = trader.UniqueID;
            Autotest.RequireRun().Mode.SimMode.Wanted.WarTriggeredByPlayer(trader);
            Autotest.Check(me.IsEnemiesWith(trader), $"{trader.Metadata.PlainShipName} is an enemy of the player");
        };
        // ai_trader_place <factor>: lines up the player's ships on one ray from the trade ship. The hull of the nearest one is the
        // trade ship's radar radius × factor from the trade ship; each next one sits 50 behind the one before.
        Autotest.Commands["ai_trader_place"] = arg =>
        {
            var trader = Trader();
            var sim = trader.Sim!;
            var ships = sim.Ships.HumanPlayerShips.OrderBy(s => s.UniqueID).ToList();
            if (ships.Count == 0) throw new InvalidOperationException("the player has no ship");
            var dir = Vector2.FromAngle(trader.DetWorldCenter.DirectionTo(ships[0].DetWorldCenter));
            float edge = trader.Sensors.RadarRadius * float.Parse(arg.Trim(), CultureInfo.InvariantCulture);
            foreach (var ship in ships)
            {
                Autotest.Teleport(ship, trader.DetWorldCenter + dir * (edge + ship.WorldBoundingRadius));
                edge += 2 * ship.WorldBoundingRadius + 50f;
            }
            Log.Info($"AUTOTEST ai_trader_place: {ships.Count} player ships, nearest hull at {trader.Sensors.RadarRadius * float.Parse(arg.Trim(), CultureInfo.InvariantCulture):0} from {trader.Metadata.PlainShipName} (radar {trader.Sensors.RadarRadius:0})");
        };
        // ai_trader_clear: every enemy of the picked trade ship that is not a human ship, live or in stasis, leaves the system, so only
        // the player decides whether it flees. A pirate of the test world near the trade ship held the flee (CI full suites, #184).
        Autotest.Commands["ai_trader_clear"] = _ =>
        {
            var trader = Trader();
            var sim = trader.Sim!;
            var live = sim.Ships.Where(s => s != trader && !s.IsHumanPlayerShip && s.IsEnemiesWith(trader)).OrderBy(s => s.UniqueID).ToList();
            foreach (var s in live) sim.Ships.Remove(s, dispose: true, handleLostShip: false);
            var stasis = sim.Stasis.OfType<Cosmoteer.Simulation.Stasis.StasisShipSpawner>()
                .Where(s => sim.Mode.AreEnemies(s.ObjectAllegiance, trader.Metadata.PlayerIndex) && !Autotest.RequireRun().Game.HumanPlayersIndexes.Contains(s.ObjectAllegiance))
                .OrderBy(s => s.ReservedObjectID).ToList();
            foreach (var s in stasis) sim.Stasis.RemoveStasisSpawner(s);
            Log.Info($"AUTOTEST ai_trader_clear: {live.Count} live and {stasis.Count} stasis enemies of {trader.Metadata.PlainShipName} left the system");
        };
        Autotest.Fields["ai_trader_fleeing"] = () => _trader is { } id && Autotest.RequireRun().Game.Sim.Ships[id] is null && !InStasis(id) ? 0
            : Trader().AI!.GetStrategyModule<AIFleeFromEnemiesModule>()!._isFleeing ? 1 : 0;
    }

    static Ship Trader()
    {
        var sim = Autotest.RequireRun().Game.Sim;
        if (_trader is not { } id) throw new InvalidOperationException("no trade ship picked (run ai_trader_want first)");
        return sim.Ships[id] ?? throw new InvalidOperationException(InStasis(id) ? "the trade ship went into stasis" : "the trade ship left the system");
    }

    static bool InStasis(ObjectID id) =>
        Autotest.RequireRun().Game.Sim.Stasis.Any(s => s is Cosmoteer.Simulation.Stasis.StasisShipSpawner sp && sp.ReservedObjectID == id);

    static Ship Player() => Autotest.RequireRun().Game.Sim.Ships.HumanPlayerShips.OrderBy(s => s.UniqueID).FirstOrDefault()
        ?? throw new InvalidOperationException("the player has no ship");
}
