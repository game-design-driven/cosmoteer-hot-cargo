using System.Globalization;
using Cosmoteer.Game;
using Cosmoteer.Modes.Career;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Stasis;
using Halfling.Geometry;
using HotCargo.Core;
using HotCargo.Dev;

namespace HotCargo.Hunters;

/// <summary>Autotest commands and fields for the Hunters area.</summary>
internal static class HunterAutotest
{
    static double _markedDistance;
    static readonly HashSet<ObjectID> _taken = [];

    internal static void Register()
    {
        Autotest.Fields["hunterspending"] = () => Autotest.RequireRun().State.Hunters.Pending.Count;
        Autotest.Fields["hunterfuelmin_spawn"] = () => HunterSpawner.LastSpawnFuelMin;
        Autotest.Fields["hunterfuelmin"] = () => HunterSpawner.Hunters(Sim()).Select(h => HunterSpawner.Fuel(Autotest.RequireRun(), h)).DefaultIfEmpty(-1).Min();

        Autotest.Fields["hunters"] = () => HunterSpawner.Hunters(Sim()).Count();
        Autotest.Fields["hunters_staying"] = () => HunterSpawner.Hunters(Sim()).Count(h => h.AI?.GetStrategyModule<Ai.FleeStrategy>() is not { Fleeing: true });
        Autotest.Fields["hunterdistmin"] = () => Distances().DefaultIfEmpty(double.NaN).Min();
        Autotest.Fields["hunterdistmax"] = () => Distances().DefaultIfEmpty(double.NaN).Max();
        Autotest.Fields["hunterdist"] = () => Distances().DefaultIfEmpty(double.NaN).Average();
        Autotest.Fields["hunterdistdelta"] = () => Distances().DefaultIfEmpty(double.NaN).Average() - _markedDistance;
        Autotest.Fields["huntertiermin"] = () => Tiers().DefaultIfEmpty(-1).Min();
        Autotest.Fields["huntertiermax"] = () => Tiers().DefaultIfEmpty(-1).Max();
        Autotest.Fields["hunterindices"] = () => HunterSpawner.Hunters(Sim()).Select(h => h.Metadata.PlayerIndex).Distinct().Count();
        Autotest.Fields["huntershostile"] = () =>
        {
            var sim = Sim();
            var humans = sim.Ships.HumanPlayerSignificantShips.ToList();
            return humans.Count > 0 && HunterSpawner.Hunters(sim).All(h => humans.All(h.IsEnemiesWith)) ? 1 : 0;
        };
        Autotest.Fields["huntersattacking"] = () =>
            HunterSpawner.Hunters(Sim()).Count(h => h.Commands.CurConfirmedCommand is Cosmoteer.Ships.Commands.AttackCommand);

        Autotest.Commands["takehunters"] = _ =>
        {
            var sim = Sim();
            int player = Autotest.RequireRun().Game.HumanPlayersIndexes[0];
            foreach (var h in HunterSpawner.Hunters(sim).ToList())
            {
                sim.Mode.SetReducedShipAllegiance(h, Cosmoteer.PlayerIndexes.Junk, -1);
                SimQueries.CullHomeless(h);
                h.Metadata.PlayerIndex = player;
                _taken.Add(h.UniqueID);
                Log.Info($"AUTOTEST players took over hunter {h.Metadata.PlainShipName} id={h.UniqueID}");
            }
        };
        Autotest.Fields["hunterstaken"] = () => Sim().Ships.HumanPlayerShips.Count(s => _taken.Contains(s.UniqueID));
        Autotest.Fields["huntertagplayers"] = () => Sim().Ships.HumanPlayerShips.Count(s => s.HasTag(HunterSpawner.HunterTag));
        Autotest.Fields["huntersides"] = () => HunterSpawner.SideIndexes(Sim(), (CareerSimModeManager)Sim().Mode).Count;
        Autotest.Fields["hunterstasis"] = () => SimQueries.TaggedShips(Sim(), HunterSpawner.HunterTag).Count(h => h.Live is null);
        Autotest.Commands["stasishunters"] = _ =>
        {
            var sim = Sim();
            Vector2 center = FleetCenter(sim);
            foreach (var h in HunterSpawner.Hunters(sim).ToList())
            {
                Autotest.Teleport(h, center + Vector2.FromAngle(center.DirectionTo(h.DetWorldCenter)) * (sim.Rules.StasisLiveRange * 4f));
                if (h.OnEnteringStasis())
                {
                    sim.Ships.Remove(h, dispose: false, handleLostShip: false);
                    sim.Stasis.AddStasisSpawner(new SimStasisManager.SerializedStasisShip(h, sim));
                }
                Log.Info($"AUTOTEST hunter {h.Metadata.PlainShipName} id={h.UniqueID} in stasis");
            }
        };

        Autotest.Commands["apart"] = arg =>
        {
            var sim = Sim();
            float distance = float.Parse(arg.Trim(), CultureInfo.InvariantCulture);
            int me = Autotest.ActingPlayerIndex;
            var other = sim.Ships.HumanPlayerSignificantShips.Where(s => s.Metadata.PlayerIndex != me).OrderBy(s => s.Metadata.PlayerIndex).ThenBy(s => s.UniqueID).FirstOrDefault()
                ?? throw new InvalidOperationException("no ship of another player");
            var mine = sim.Ships.HumanPlayerSignificantShips.Where(s => s.Metadata.PlayerIndex == me).OrderBy(s => s.UniqueID).ToList();
            for (int i = 0; i < mine.Count; i++)
                Autotest.Teleport(mine[i], Autotest.ClearSpotNear(sim, other.DetWorldCenter, distance + i * 300f, mine[i].WorldBoundingRadius));
            Log.Info($"AUTOTEST apart: player {me} moved {mine.Count} ships {distance:0} from {other.Metadata.PlainShipName}");
        };
        Autotest.Fields["hunterwaves"] = () => HunterSpawner.WavesSpawned;
        Autotest.Commands["maxhunters"] = arg => Autotest.RequireRun().T.Hunters.MaxLiveHunters = int.Parse(arg, CultureInfo.InvariantCulture);
        Autotest.Commands["strikeinterval"] = arg => Autotest.RequireRun().T.Hunters.StrikeWaveIntervalSeconds = float.Parse(arg, CultureInfo.InvariantCulture);
        Autotest.Commands["markhunters"] = _ =>
        {
            _markedDistance = Distances().DefaultIfEmpty(double.NaN).Average();
            Log.Info($"AUTOTEST hunters marked at mean distance {_markedDistance:0}");
        };
        Autotest.Commands["hunters"] = arg =>
        {
            var sim = Sim();
            var career = (CareerSimModeManager)sim.Mode;
            Vector2 center = FleetCenter(sim);
            foreach (var h in HunterSpawner.Hunters(sim))
                Log.Info($"AUTOTEST HUNTER {arg}: {h.Metadata.PlainShipName} id={h.UniqueID} tier={career.GetShipTier(h)} player={h.Metadata.PlayerIndex} " +
                         $"dist={h.DetWorldCenter.DistanceTo(in center):0} health={HunterOrders.HealthFraction(h):0.00} fuel={HunterSpawner.Fuel(Autotest.RequireRun(), h)} ai={h.AI?.Rules.ID} cmd={h.Commands.CurConfirmedCommand?.GetType().Name}");
        };
        Autotest.Commands["damagehunters"] = arg =>
        {
            float fraction = float.Parse(arg, CultureInfo.InvariantCulture);
            foreach (var h in HunterSpawner.Hunters(Sim()).ToList())
                foreach (var part in h.Parts.ToList())
                    part.Health = Math.Max(1, (int)(part.Rules.MaxHealth * fraction));
        };
    }

    static SimRoot Sim() => Autotest.RequireRun().Game.Sim;

    static Vector2 FleetCenter(SimRoot sim) => SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no human ships");

    static IEnumerable<double> Distances()
    {
        var sim = Sim();
        Vector2 center = FleetCenter(sim);
        return HunterSpawner.Hunters(sim).Select(h => (double)h.DetWorldCenter.DistanceTo(in center)).ToList();
    }

    static IEnumerable<int> Tiers()
    {
        var sim = Sim();
        var career = (CareerSimModeManager)sim.Mode;
        return HunterSpawner.Hunters(sim).Select(h => career.GetShipTier(h) ?? -1).ToList();
    }
}
