using Cosmoteer.Data;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Localization;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Commands;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using Halfling.Random;
using Halfling.Serialization;
using HotCargo.Core;

namespace HotCargo.Events;

/// <summary>A running rescue tow (spec 2352). Saved in EventsState.</summary>
[ReflectiveSerialization(Explicit = true)]
public sealed class RescueTowState
{
    [Serialize] public ObjectID Towed;
    [Serialize] public ObjectID Tug;
    /// <summary>False while the tug flies to the ship; true once the tow line holds.</summary>
    [Serialize(Optional = true)] public bool Pulling;
    /// <summary>Game seconds at which a leaving tug leaves the sim, or -1 while it tows.</summary>
    [Serialize(Optional = true)] public double LeaveAt = -1;
    /// <summary>The station that the beacon picked; the content mission rescue_tow delivers to it.</summary>
    [Serialize] public Vector2 Destination;
}

/// <summary>
/// Spec 2351, 2352: the Rescue Beacon. Its item action (handler "rescue") starts the rescue tow mission (the content slot Rescue.Tow,
/// with the firing ship as the towed ship), takes the fee from the player who fired it, adds heat and spawns a tug. The sim tick
/// flies the tug to the ship, then to the station, and drags the ship on a tow line. Everything runs in the sim, so co-op stays in step.
/// </summary>
public static class RescueBeacon
{
    internal static readonly ID<SimObjectSpawner> TowedTag = new("hc_rescue_towed");
    static readonly ID<SimObjectSpawner> StationTag = new("trade_station");
    public static readonly ID<SimObjectSpawner> TugTag = new("hc_rescue_tug");
    const string TugSpawn = "RescueTug";

    /// <summary>Test only: rescues that reached their station since the game started.</summary>
    internal static int Arrivals;

    static string Text(string key, params object?[] args) => Strings.FormatText("HotCargoItems/" + key, args);

    public static readonly ID<Cosmoteer.Resources.ResourceRules> Id = new("yarden_zamir.rescue_beacon");

    /// <summary>Spec 2351: the beacon's price in a station's trade window: Events.RescueBeaconPrice money units at the current tier.</summary>
    public static int Price(Run run) => EventRunner.Credits(run, run.T.Events.RescueBeaconPrice, 0f, run.CurrentTier, 0);

    /// <summary>
    /// Spec 2351: stations sell the beacon at its price and buy it back at half, like fuel. All inputs are sim state, so every client
    /// computes the same price. The Factions heat markup runs after this (lower priority), as for every good.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(Cosmoteer.Modes.Career.CareerSimModeManager))]
    static class PricePatches
    {
        [HarmonyLib.HarmonyPostfix, HarmonyLib.HarmonyPatch(nameof(Cosmoteer.Modes.Career.CareerSimModeManager.GetResourceBuyCost))]
        static void BuyCost(Cosmoteer.Modes.Career.CareerSimModeManager __instance, ID<Cosmoteer.Resources.ResourceRules> resourceType, ref int __result)
        {
            if (resourceType == Id && Tech.TechPrice.For(__instance) is { } run) __result = Price(run);
        }

        [HarmonyLib.HarmonyPostfix, HarmonyLib.HarmonyPatch(nameof(Cosmoteer.Modes.Career.CareerSimModeManager.GetResourceSellRefund))]
        static void SellRefund(Cosmoteer.Modes.Career.CareerSimModeManager __instance, ID<Cosmoteer.Resources.ResourceRules> resourceType, ref int __result)
        {
            if (resourceType == Id && Tech.TechPrice.For(__instance) is { } run) __result = Price(run) / 2;
        }
    }

    /// <summary>The fee in credits now: Events.RescueFee event money units at the current tier.</summary>
    public static int Fee(Run run) => EventRunner.Credits(run, run.T.Events.RescueFee, 0f, run.CurrentTier, 0);

    /// <summary>
    /// Spec 2351: the nearest trade station (live or in stasis) whose owner is not hostile to the ship, or null. The first in the
    /// collection's order on a tie, so every machine picks the same one.
    /// </summary>
    static Vector2? Destination(SimRoot sim, Ship ship) =>
        Missions.MissionArea.ExistingSpawnTags(sim).GetValueOrDefault(StationTag)?
            .Where(st => st.UniqueID is not null && (st.PlayerIndex is not { } owner || !ship.IsEnemiesWith(owner)))
            .MinBy(st => st.Location.Center.DistanceTo(ship.DetWorldCenter))?.Location.Center;

    internal sealed class Handler : IItemActionHandler
    {
        public ItemActionResult Run(Run run, SimRoot sim, Part part, int playerIndex)
        {
            var ship = part.Ship ?? throw new InvalidOperationException("the beacon's part has no ship");
            var s = run.State.Events;
            var t = run.T.Events;
            string name = ship.Metadata.XmlShipName;
            if (s.Rescues.Any(r => r.Towed == ship.UniqueID && r.LeaveAt < 0)) return new(Text("RescueBusyFmt", name), Used: false);

            if (Destination(sim, ship) is not { } destination) return new(Text("RescueNoStationFmt", name), Used: false);
            // The mission finds the firing ship by a tag that only this start sees, and the station as the nearest one to the start point.
            ship.Tags ??= [];
            bool tagged = ship.Tags.Add(TowedTag);
            bool started;
            try { started = Slots.Rescue.Tow.Start(sim, new FastRand(sim.Rand.UInt64()), destination); }
            finally { if (tagged) ship.Tags.Remove(TowedTag); }
            if (!started) throw new InvalidOperationException($"the rescue tow of {ship.Metadata.PlainShipName} did not start, with a station at {destination}");

            // Too little money: the tug takes what there is and comes anyway. A rescue must not fail for money.
            var player = run.Game.GetPlayerState(playerIndex, deterministic: true);
            int paid = Math.Min(Fee(run), Math.Max(0, player.Money));
            player.AddMoney(-paid);
            string heat = run.AddHeat(t.RescueHeat * t.HeatScale, sim).ToString("+0;-0;0");

            var tugs = sim.Ships.Where(x => x.HasTag(TugTag)).Select(x => x.UniqueID).ToHashSet();
            EventLibrary.Spawn(TugSpawn).Generate(sim, new FastRand(sim.Rand.UInt64()), loadInstantly: true, rootLoc: ship.DetWorldCenter, addExistingSpawnTags: true);
            var tug = sim.Ships.Where(x => x.HasTag(TugTag) && !tugs.Contains(x.UniqueID)).MinBy(x => x.UniqueID)
                ?? throw new InvalidOperationException($"{TugSpawn} made no live tug");
            s.Rescues.Add(new RescueTowState { Towed = ship.UniqueID, Tug = tug.UniqueID, Destination = destination });
            Move(tug, ship.DetWorldCenter);
            Log.Info($"rescue: {ship.Metadata.PlainShipName} fired the beacon; player {playerIndex} paid {paid}, heat {heat}, tug {tug.Metadata.PlainShipName}");
            return new(Text("RescueFiredFmt", name, paid.ToString("N0"), heat), Used: true);
        }

        public string? ToolTip(Run run, Part part) =>
            Text("RescueTipFmt", Fee(run).ToString("N0"), (run.T.Events.RescueHeat * run.T.Events.HeatScale).ToString("0.#"));
    }

    static void Move(Ship ship, Vector2 to) =>
        ship.Commands.EnqueueCommand(new MoveCommand(ship, ship.Commands.AllocGlobalCommandID(), to, null, CollisionAvoidanceFlags.All, isTentative: false), append: false, confirmed: true);

    /// <summary>The tug's next point to the station: around the heat zones of stars (RescueModel.Waypoint).</summary>
    static Vector2 Route(SimRoot sim, Vector2 from, Vector2 to, float margin)
    {
        var zones = Worlds.HeatZone.Suns(sim).Select(s => (new System.Numerics.Vector2(s.Center.X, s.Center.Y), s.EdgeRadius)).ToList();
        var p = RescueModel.Waypoint(new(from.X, from.Y), new(to.X, to.Y), zones, margin);
        return new Vector2(p.X, p.Y);
    }

    static float Distance(Ship a, Ship b) => a.DetWorldBoundingCircle.DistanceTo(b.DetWorldBoundingCircle);

    /// <summary>Game seconds between new move orders of a tug, so it follows a ship that drifts and keeps its course.</summary>
    const double OrderSeconds = 2;

    /// <summary>Sim tick (Run.Hooks): orders and the tow line of every rescue, in start order.</summary>
    internal static void OnTick(Run run, SimRoot sim, double dt) => Errors.Guard("rescue tow tick", () =>
    {
        if (sim != run.Game.Sim) return;
        var s = run.State.Events;
        if (s.Rescues.Count == 0) return;
        var t = run.T.Events;
        double now = run.State.GameSeconds;
        bool order = Math.Floor(now / OrderSeconds) != Math.Floor((now - dt) / OrderSeconds);
        foreach (var r in s.Rescues.ToList())
        {
            var tug = sim.Ships[r.Tug];
            if (r.LeaveAt >= 0)
            {
                if (now < r.LeaveAt && tug is not null) continue;
                if (tug is not null) sim.Ships.Remove(tug, dispose: true, handleLostShip: false);
                s.Rescues.Remove(r);
                continue;
            }
            var towed = sim.Ships[r.Towed];
            if (tug is null || tug.IsJunk)
            {
                s.Rescues.Remove(r);
                Log.Info("rescue: the tug is gone");
                if (towed is not null) Say(run.Game, Text("RescueTugLostFmt", towed.Metadata.XmlShipName));
                continue;
            }
            if (towed is null || Content.Escorts.ShipDelivery.ArrivedAtStation(run.Game, sim, towed, r.Destination))
            {
                // Done (arrived, the mission's own rule, spec 1877) or ended (the ship is gone): the tug flies off and leaves the sim. A
                // mission that the players drop from the log does not stop the tug.
                if (towed is not null)
                {
                    Arrivals++;
                    Say(run.Game, Text("RescueArrivedFmt", towed.Metadata.XmlShipName));
                }
                r.LeaveAt = now + t.RescueTugLeaveSeconds;
                Move(tug, tug.DetWorldCenter + (tug.DetWorldCenter - (towed?.DetWorldCenter ?? tug.DetWorldCenter) + new Vector2(1f, 0f)).Normalize() * 5000f);
                Log.Info($"rescue: tow of {r.Towed} ended (towed live: {towed is not null}); the tug leaves");
                continue;
            }
            float d = Distance(tug, towed);
            if (!r.Pulling)
            {
                if (d <= t.RescueTowLength)
                {
                    r.Pulling = true;
                    Move(tug, Route(sim, tug.DetWorldCenter, r.Destination, t.RescueSunMargin));
                    Log.Info($"rescue: the tug has {towed.Metadata.PlainShipName} on the line");
                }
                else if (order) Move(tug, towed.DetWorldCenter);
                continue;
            }
            if (order) Move(tug, Route(sim, tug.DetWorldCenter, r.Destination, t.RescueSunMargin));
            // The tow line: past its length, the towed ship takes the tug's velocity plus a pull toward it.
            if (d <= t.RescueTowLength) continue;
            Vector2 dir = (tug.DetWorldCenter - towed.DetWorldCenter).Normalize();
            towed.Physics.Body.LinearVelocity = tug.Physics.Body.LinearVelocity + dir * ((d - t.RescueTowLength) * t.RescueTowPull);
        }
    });

    /// <summary>UI only: every machine shows the same line in the center and in the chat.</summary>
    static void Say(GameRoot game, string xml)
    {
        Ux.UxKit.CenterText(game, xml);
        Ux.UxKit.ChatLine(game, xml);
    }
}
