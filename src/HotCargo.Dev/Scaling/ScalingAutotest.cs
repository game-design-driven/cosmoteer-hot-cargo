using System.Globalization;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Gui;
using Cosmoteer.Modes;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Simulation;
using Halfling;
using Halfling.Geometry;
using Halfling.Random;
using HotCargo.Core;
using HotCargo.Dev;

namespace HotCargo.Scaling;

/// <summary>Autotest commands and fields for the Scaling area (spec 330 to 336).</summary>
internal static class ScalingAutotest
{
    static readonly ID<SimObjectSpawner> BountyShipTag = new("bounty_ship");
    static int _fleetShips, _fleetTargets, _tagCount;

    internal static void Register()
    {
        Autotest.Commands["enemyplayers"] = arg => Autotest.RequireRun().Test.EnemyScaleTestPlayers = arg == "off" ? null : int.Parse(arg, CultureInfo.InvariantCulture);
        Autotest.Commands["enemyscale"] = arg =>
        {
            float setting = float.Parse(arg, CultureInfo.InvariantCulture);
            ScalingModel.Snap(setting);
            Autotest.RequireRun().State.EnemyScale = setting;
        };
        Autotest.Commands["enemysetting"] = arg => App.Preferences.Set(NewGameUi.PreferenceKey, (int)Math.Round(float.Parse(arg, CultureInfo.InvariantCulture) * 10f));
        Autotest.Commands["newgameui"] = _ =>
        {
            var gui = new CareerSPModeConfigGui();
            App.Director.PushState(gui.CreateGame());
            Autotest.Wait(5);
        };
        Autotest.Commands["newcareerscreen"] = arg =>
        {
            var mode = SPModes.ModesInOrder.Single(m => m.ConfigGuiType == typeof(CareerSPModeConfigGui));
            var dialog = new NewGameConfigDialog(new NewGameDialog(showFakeBackground: false), mode, showFakeBackground: false);
            if (arg == "notips") dialog.ToolTipDisplay = null;
            foreach (var open in App.Director.States.OfType<NewGameConfigDialog>().ToList()) App.Director.PopState(open);
            App.Director.PushState(dialog);
            Autotest.Wait(2);
        };
        Autotest.Commands["scalebounty"] = arg => SpawnBounty(Autotest.RequireRun(), arg switch
        {
            "fleet" => true,
            "single" => false,
            _ => throw new InvalidOperationException("scalebounty needs: fleet | single"),
        });
        Autotest.Commands["counttag"] = arg =>
        {
            _tagCount = SimQueries.TaggedShips(Game().Sim, new ID<SimObjectSpawner>(arg)).Count;
            Log.Info($"AUTOTEST {_tagCount} ships tagged {arg}");
        };

        Autotest.Fields["enemysetting"] = () => EnemyScale.Setting(Game());
        Autotest.Fields["enemyfactor"] = () => EnemyScale.Factor(Game().Sim);
        Autotest.Fields["fightfactor"] = () => Math.Round(EnemyScale.FightFactor(Game().Sim) * 1000);
        Autotest.Fields["fleetships"] = () => _fleetShips;
        Autotest.Fields["fleettargets"] = () => _fleetTargets;
        Autotest.Fields["tagcount"] = () => _tagCount;
        Autotest.Fields["vanillainit"] = () => Autotest.RequireRun().Mode.Init.GetType() == typeof(CareerInit) ? 1 : 0;
    }

    static Cosmoteer.Game.GameRoot Game() => Autotest.Game ?? throw new InvalidOperationException("no game");

    static void SpawnBounty(Run run, bool fleetBounty)
    {
        var sim = run.Game.Sim;
        var spawner = Missions.MissionArea.AllSpawners(((CareerSimModeManager)sim.Mode).SectorType.SystemGenerator.Spawners)
            .OfType<ShipSpawner>().Distinct().SingleOrDefault(s => s.Tags?.Contains(BountyShipTag) == true && (s.Criteria?.FleetTierRemapTable is not null) == fleetBounty)
            ?? throw new InvalidOperationException($"no vanilla {(fleetBounty ? "fleet" : "single")} bounty spawner in the sector generator");
        var criteria = spawner.Criteria!;
        var objects = Missions.MissionArea.ExistingSpawnTags(sim);
        int before = objects.TryGetValue(BountyShipTag, out var old) ? old.Count : 0;
        Vector2 at = (SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no human ships")) + new Vector2(2500f, 0f);
        var parentTree = new List<SimSpawner.SpawnedObject> { new(at) };
        uint batch = 0, fleet = 0;
        (bool UseTierField, Range<int>? Tier) saved = (criteria.UseTierField, criteria.Tier);
        try
        {
            criteria.UseTierField = false;
            criteria.Tier = new Range<int>(3, 3);
            spawner.Spawn(sim, new FastRand(777UL), parentTree, 0, ref batch, ref fleet, loadInstantly: true, [], objects, null, 0f);
        }
        finally
        {
            (criteria.UseTierField, criteria.Tier) = saved;
        }
        var ships = objects[BountyShipTag].Skip(before).Select(o => o.UniqueID).ToHashSet();
        _fleetShips = ships.Count;
        var defeat = new List<DefeatShipsObjective>();
        foreach (var m in Missions.MissionArea.Offers(sim)) m.GetObjectives(defeat);
        var mission = defeat.FirstOrDefault(d => d.TargetShips.Any(t => ships.Contains(t.ShipID)))
            ?? throw new InvalidOperationException("the bounty mission does not target the spawned ships");
        _fleetTargets = mission.TargetShips.Count(t => ships.Contains(t.ShipID));
        Log.Info($"AUTOTEST {(fleetBounty ? "fleet" : "single")} bounty: {_fleetShips} ships, {_fleetTargets} mission targets, factor {EnemyScale.Factor(sim):0.00}");
    }
}
