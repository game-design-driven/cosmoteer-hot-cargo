using System.Globalization;
using Cosmoteer;
using Cosmoteer.GalaxyMap;
using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Game.Multiplayer.MPInputs;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Rewards;
using Cosmoteer.Ships.Crew.Jobs;
using HotCargo.Core;
using HotCargo.Dev;

namespace HotCargo.Journey;

/// <summary>Autotest commands and fields for the Journey area (Buyer, run map, and Lockdown).</summary>
internal static class JourneyAutotest
{
    static int LowTier(Run run, MapNode n) =>
        run.Mode.GetMapNodeData(n).TierRange?.Min ?? throw new InvalidOperationException($"node {n.Name} has no tier");

    internal static void Register()
    {
        Autotest.Commands["buyer"] = arg =>
        {
            var run = Autotest.RequireRun();
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            switch (parts)
            {
                case ["spawn"]:
                    Buyer.Spawn(run);
                    break;
                case ["deliver", var units]:
                    Buyer.OnDelivered(run, int.Parse(units, CultureInfo.InvariantCulture));
                    break;
                case ["goto"]:
                {
                    var sim = run.Game.Sim;
                    var ship = Autotest.ActingShip(sim) ?? throw new InvalidOperationException("no ship of the acting player");
                    var buyers = SimQueries.TaggedShips(sim, Buyer.Tag);
                    if (buyers.Count == 0) throw new InvalidOperationException("no Buyer in this system");
                    var buyer = buyers[0];
                    float shipRadius = ship.DetWorldBoundingCircle.Radius;
                    float gap = buyer.Live is { } loaded ? loaded.DetWorldBoundingCircle.Radius + shipRadius + 100f : 1200f;
                    gap += Autotest.ActingPlayerIndex * (2f * shipRadius + 50f);
                    Autotest.Teleport(ship, Autotest.ClearSpotNear(sim, buyer.Location, gap, shipRadius));
                    Log.Info($"AUTOTEST goto: ship {ship.Name} to {ship.WorldCenter}, Buyer at {buyer.Location}, loaded={buyer.Live is not null}");
                    break;
                }
                case ["sell", var count]:
                {
                    var sim = run.Game.Sim;
                    var ship = Autotest.ActingShip(sim) ?? throw new InvalidOperationException("no ship of the acting player");
                    var buyer = sim.Ships.FirstOrDefault(Buyer.IsBuyer) ?? throw new InvalidOperationException("no loaded Buyer ship");
                    var res = Tech.Vaults.TechId;
                    int units = int.Parse(count, CultureInfo.InvariantCulture);
                    var source = ship.Resources.GetBestSendingSource(res, MPValueType.Confirmed, out int have)
                        ?? throw new InvalidOperationException($"no {res} on the ship");
                    var sink = buyer.Resources.GetBestReceivingSink(res, units, MPValueType.Confirmed, out int capacity,
                        includeAnticipatedDeliveries: false, externalDelivery: true)
                        ?? throw new InvalidOperationException($"the Buyer has no room for {res}");
                    int amount = Math.Min(units, Math.Min(have, capacity));
                    int price = sim.Mode.GetResourceSellRefund(res, buyer.Metadata.PlayerIndex);
                    Log.Info($"AUTOTEST sell {amount} {res} to the Buyer at {price} each");
                    run.Game.NetManager.EnqueueInput(new MPMoveResourcesInput(source, sink, amount, ship.Jobs.AllocLocalJobID(),
                        tradeType: TradeType.Sell, pricePerResource: price));
                    break;
                }
                default:
                    throw new InvalidOperationException("buyer needs: spawn | deliver <units> | goto | sell <units>");
            }
        };
        Autotest.Commands["jump"] = arg =>
        {
            var run = Autotest.RequireRun();
            bool back = arg.Trim() == "back";
            var next = run.Game.CurrentMapNode.Connections.FirstOrDefault(n => run.State.VisitedNodes.Contains(n.UniqueID) == back)
                ?? throw new InvalidOperationException(back ? "no visited neighbor system" : "no unvisited neighbor system");
            Autotest.JumpWhenAllowed(run, next, "jump");
        };
        Autotest.Commands["maptiers"] = _ =>
        {
            var run = Autotest.RequireRun();
            foreach (var band in run.Game.Map.Nodes.GroupBy(RunMap.Band).OrderBy(g => g.Key))
            {
                var tiers = band.Select(n => LowTier(run, n)).Order().ToList();
                Log.Info($"AUTOTEST MAP band={band.Key} nodes={tiers.Count} lowTiers=[{string.Join(",", tiers)}] " +
                         $"links=[{string.Join(" ", band.Select(n => string.Join(",", n.Connections.Select(RunMap.Band))))}]");
            }
        };
        Autotest.Commands["rewardcheck"] = _ =>
        {
            var run = Autotest.RequireRun();
            var game = run.Game;
            float scale = run.T.Journey.RewardScale;
            var econ = run.Mode.EconDifficulty;
            var players = new List<PlayerState>();
            game.GetHumanPlayerStates(players, deterministic: true);
            int moneyBefore = players.Sum(p => p.Money);
            var mission = new Mission(game, Slots.Journey.Buyer.Metatype ?? throw new InvalidOperationException("the Buyer slot is not bound"));
            new MoneyReward(mission, 1000).GiveReward(game);
            int moneyGained = players.Sum(p => p.Money) - moneyBefore;
            float missionScale = run.T.Journey.MissionMoneyScale;
            int expectedMoney = (int)(1000f * (econ.MoneyRewardFactor * scale * missionScale)) / players.Count * players.Count;
            Autotest.Check(moneyGained == expectedMoney, $"money reward 1000 x econ {econ.MoneyRewardFactor} x scale {scale} x mission money {missionScale} = {expectedMoney} (actual {moneyGained})");
            int fameBefore = run.Mode.PlayerFame;
            new FameReward(10).GiveReward(game);
            int fameGained = run.Mode.PlayerFame - fameBefore;
            int expectedFame = (int)(10f * (econ.FameRewardFactor * scale));
            Autotest.Check(fameGained == expectedFame, $"fame reward 10 x econ {econ.FameRewardFactor} x scale {scale} = {expectedFame} (actual {fameGained})");
        };

        Autotest.Fields["buyers"] = () => Buyer.Count(Autotest.RequireRun().Game.Sim);
        Autotest.Fields["buyermission"] = () =>
            Autotest.RequireRun().Mode.Missions.Count(Slots.Journey.Buyer.Fills);
        Autotest.Fields["buyertrades"] = () =>
        {
            var sim = Autotest.RequireRun().Game.Sim;
            var buyer = sim.Ships.FirstOrDefault(Buyer.IsBuyer) ?? throw new InvalidOperationException("no loaded Buyer ship");
            var human = Autotest.ActingShip(sim) ?? throw new InvalidOperationException("no ship of the acting player");
            return buyer.AI?.WillTradeWith(human) == true ? 1 : 0;
        };
        Autotest.Fields["nodes"] = () => Autotest.RequireRun().Game.Map.Nodes.NodeCount;
        Autotest.Fields["mapnonbasic"] = () =>
        {
            var run = Autotest.RequireRun();
            return run.Game.Map.Nodes.Count(n => run.Mode.GetMapNodeData(n).SectorType.ID.ToString() != "basic");
        };
        Autotest.Fields["runmap"] = () => Autotest.RequireRun().Mode.Init is Cosmoteer.Modes.Career.CareerInit init && init.MapSizeIndex == JourneyArea.RunMapSizeIndex() ? 1 : 0;
        Autotest.Fields["finaltier"] = () =>
        {
            var run = Autotest.RequireRun();
            return LowTier(run, RunMap.BuyerNode(run) ?? throw new InvalidOperationException("not the run map"));
        };
        Autotest.Fields["mapsteps"] = () => RunMap.Steps(Autotest.RequireRun());
        Autotest.Fields["mapsizegap"] = () =>
        {
            var run = Autotest.RequireRun();
            int steps = RunMap.Steps(run);
            return run.Game.Map.Nodes.NodeCount - Enumerable.Range(0, steps).Sum(b => RunMapModel.Width(b, steps));
        };
        Autotest.Fields["startband"] = () =>
        {
            var run = Autotest.RequireRun();
            return RunMap.Band(run.Game.Map.Nodes.Single(n => run.Mode.GetMapNodeData(n).IsInitNode));
        };
        Autotest.Fields["buyerprice"] = () =>
        {
            var sim = Autotest.RequireRun().Game.Sim;
            double toBuyer = sim.Mode.GetResourceSellRefund(Tech.Vaults.TechId, PlayerIndexes.Neutral);
            double plain = sim.Mode.GetResourceSellRefund(Tech.Vaults.TechId, null);
            return plain > 0 ? toBuyer / plain : throw new InvalidOperationException("tech has no sell price");
        };
        Autotest.Fields["delivered"] = () => Autotest.RequireRun().State.DeliveredUnits;
        Autotest.Fields["score"] = () => Autotest.RequireRun().State.Score;

        RegisterLockdown();
    }

    static void RegisterLockdown()
    {
        static Run R() => Autotest.RequireRun();
        static List<MapNode> Here() => Lockdown.Choices(R(), R().Game.CurrentMapNode);
        Autotest.Fields["line_choices"] = () => Here().Count;
        Autotest.Fields["line_closed"] = () => Here().Count(n => Lockdown.Closed(R(), n));
        Autotest.Fields["line_closed_gap"] = () =>
            Here().Count(n => Lockdown.Closed(R(), n)) - Here().Count(n => Lockdown.Threshold(R(), n) is { } l && R().State.Heat >= l);
        Autotest.Fields["line_warned"] = () => R().State.Journey.Choices.Values.Count(c => c.Warned >= 2);
        Autotest.Fields["line_wave_due"] = () => R().State.Journey.ClosedWaveAt >= 0 ? 1 : 0;
        Autotest.Commands["line_mapfit"] = _ =>
        {
            var map = R().Game.Map;
            var xs = map.Nodes.Select(n => n.Location.X).ToList();
            var ys = map.Nodes.Select(n => n.Location.Y).ToList();
            var vc = map.ViewController;
            vc.ClearFocus(clearFramesOfReferenceAndRotation: true);
            vc.FRLocation = new Halfling.Geometry.Vector2((xs.Min() + xs.Max()) / 2f, (ys.Min() + ys.Max()) / 2f);
            float size = Math.Max(xs.Max() - xs.Min(), ys.Max() - ys.Min()) + 2f * RunMapModel.RowGap;
            vc.ZoomToFit(new Halfling.Geometry.Vector2(size, size), instant: true);
        };
        Autotest.Commands["line_tips"] = _ =>
        {
            foreach (var n in R().Game.Map.Nodes.OrderBy(RunMap.Band).ThenBy(n => n.Location.Y))
                Log.Info($"AUTOTEST LINE band={RunMap.Band(n)} {n.Name}: closed={Lockdown.Closed(R(), n)}{LockdownMap.Lines(R(), n).Replace('\n', ' ')}");
        };
        Autotest.Commands["line_relaycam"] = arg =>
        {
            var run = R();
            var dest = Here().FirstOrDefault(n => Lockdown.Closed(run, n))
                ?? Here().FirstOrDefault(n => run.State.Journey.Choices.TryGetValue(n.UniqueID, out var c) && c.Warned > 0)
                ?? throw new InvalidOperationException("no closed or warned choice");
            var gate = Cosmoteer.Ships.Special.FtlGate.GetGateForDestination(run.Game.Sim, dest)
                ?? throw new InvalidOperationException($"no relay to {dest.Name}");
            var at = gate.DetWorldCenter;
            Log.Info($"AUTOTEST LINE relay to {dest.Name} at {at}");
            var ship = Autotest.ActingShip(run.Game.Sim) ?? throw new InvalidOperationException("no own ship");
            Autotest.Teleport(ship, Autotest.ClearSpotNear(run.Game.Sim, at, 900f, ship.DetWorldBoundingCircle.Radius));
            Autotest.Commands["camera"](string.Create(CultureInfo.InvariantCulture, $"{at.X} {at.Y} {arg.Trim()}"));
        };
        Autotest.Commands["line_jump"] = arg =>
        {
            var run = R();
            var choices = Here();
            bool closed = arg.Trim() == "closed";
            var next = choices.FirstOrDefault(n => Lockdown.Closed(run, n) == closed && n != RunMap.BuyerNode(run));
            if (next is null && closed) next = run.Test.LockdownTestClosed = choices.FirstOrDefault() ?? throw new InvalidOperationException("no choice");
            if (next is null) throw new InvalidOperationException($"no {arg} choice");
            Autotest.JumpWhenAllowed(run, next, "line_jump");
        };
    }
}
