using System.Globalization;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Modes.Career;
using Cosmoteer.Ships;
using HotCargo.Contracts;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Hunters;
using HotCargo.Tech;

namespace HotCargo.RunModes;

/// <summary>Autotest commands and fields for the RunModes area (spec 680 to 689).</summary>
internal static class RunModesAutotest
{
    static double _feeRatio = double.NaN;
    static double _markFeeScale = double.NaN;
    static float _markHeat;
    static double _markSeconds;

    static Run R() => Autotest.RequireRun();

    internal static void Register()
    {
        Autotest.Fields["rm_heatrate"] = () => R().Pressure().HeatRate;
        Autotest.Fields["rm_ships"] = () => R().Pressure().HunterShips;
        Autotest.Fields["rm_tiers"] = () => Difficulty.ExtraHunterTiers(R());
        Autotest.Fields["rm_fees"] = () => R().Pressure().ContractFees;
        Autotest.Fields["rm_tech"] = () => R().Pressure().TechValue;
        Autotest.Fields["rm_techgap"] = () => Math.Abs(R().TechValue() / (double)BaseTechValue(R()) - R().Pressure().TechValue);
        Autotest.Fields["rm_feegap"] = () => Math.Abs(_feeRatio / (FeeScale(R()) / _markFeeScale) - 1);
        Autotest.Fields["rm_rategap"] = () =>
        {
            var run = R();
            double minutes = (run.State.GameSeconds - _markSeconds) / 60.0;
            if (minutes <= 0) throw new InvalidOperationException("no game time since rm_ratemark");
            double expected = run.HeatMultiplier(run.State.FleetTech) * run.T.Heat.HeatPerGameMinute;
            return Math.Abs((run.State.Heat - _markHeat) / minutes / expected - 1);
        };
        Autotest.Fields["rm_levels_without_row"] = () => LevelsWithoutRow(R().T.RunModes);
        Autotest.Fields["ironman"] = () => R().Mode.IsIronmanModeEnabled ? 1 : 0;
        Autotest.Fields["ironmansave"] = () => File.Exists(R().Mode.IronmanSavePath) ? 1 : 0;
        Autotest.Fields["lastsave"] = () => R().Game.LastSaveFile is { } f && File.Exists(f) ? 1 : 0;
        Autotest.Fields["ironmandeleted"] = () => Ironman.Deleted;
        Autotest.Fields["ironmanlosslines"] = () => Ironman.LossLinesShown;
        Autotest.Fields["ironmanwinlines"] = () => RunModesArea._winLinesShown;
        Autotest.Fields["strikemusic"] = () => StrikeMusic.Active ? 1 : 0;
        Autotest.Fields["musicbattle"] = () => GameApp.Music is { } m ? m.Parameters.Battle ? 1 : 0 : -1;

        Autotest.Commands["rm_set"] = arg => Autotest.SetField(R().T.RunModes, arg);
        Autotest.Commands["rm_difficulty"] = arg =>
        {
            var a = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (a.Length != 3) throw new InvalidOperationException("rm_difficulty needs: combat economy crew");
            var net = R().Game.NetManager;
            net.EnqueueInput(new CareerModeSettingsTab.MPSetCombatDifficultyInput(new ID<CombatDifficultyRules>(a[0])));
            net.EnqueueInput(new CareerModeSettingsTab.MPSetEconDifficultyInput(new ID<EconDifficultyRules>(a[1])));
            net.EnqueueInput(new CareerModeSettingsTab.MPSetCrewScarcityInput(new ID<CrewScarcityRules>(a[2])));
            Autotest.WaitFor(() => Difficulty.Levels(R().Mode).Select(l => l.Level).SequenceEqual(a), 10, $"difficulty {arg}");
        };
        Autotest.Commands["rm_feecheck"] = _ => FeeCheck(R());
        Autotest.Commands["rm_feemark"] = _ => _markFeeScale = FeeScale(R());
        Autotest.Commands["rm_ratemark"] = _ => (_markHeat, _markSeconds) = (R().State.Heat, R().State.GameSeconds);
        Autotest.Commands["rm_check_levels"] = _ => CheckLevels(R());
        Autotest.Commands["rm_expect_stage"] = arg =>
        {
            var run = R();
            var (ships, tier) = ExpectedStage(run, arg);
            var sim = run.Game.Sim;
            var career = (CareerSimModeManager)sim.Mode;
            int count = SimQueries.TaggedShips(sim, HunterSpawner.HunterTag).Count;
            var tiers = HunterSpawner.Hunters(sim).Select(h => career.GetShipTier(h) ?? -1).ToList();
            Autotest.Check(count == ships, $"stage {arg}: {ships} hunters (actual {count})");
            Autotest.Check(tiers.All(t => t <= tier && t >= Math.Max(1, tier - 2)), $"stage {arg}: hunter tiers near {tier} (actual [{string.Join(", ", tiers)}])");
        };
        Autotest.Commands["rm_log"] = arg =>
        {
            var run = R();
            var p = run.Pressure();
            Log.Info($"AUTOTEST RUNMODES {arg}: levels=[{string.Join(", ", Difficulty.Levels(run.Mode).Select(l => l.Level))}] heatRate={p.HeatRate:0.###} " +
                     $"ships={p.HunterShips:0.###} tiers={p.HunterTiers} fees={p.ContractFees:0.###} tech={p.TechValue:0.###} heatMult={run.HeatMultiplier(run.State.FleetTech):0.###} " +
                     $"techValue={run.TechValue()} baseTech={BaseTechValue(run)} intro=\"{Difficulty.IntroLine(run)}\"");
        };
        Autotest.Commands["rm_check_paneltip"] = _ => CheckPanelTip(R());
        Autotest.Commands["rm_showpaneltip"] = _ =>
        {
            var panel = HeatPanelOf(R());
            (panel.GetToolTipDisplay() ?? throw new InvalidOperationException("the heat panel has no tooltip display")).SetToolTipSource(panel.ToolTips);
            Autotest.Wait(1.5);
        };
        Autotest.Fields["rm_tipshown"] = () =>
        {
            var box = R().Game.Gui.ToolTipRight;
            return box.ToolTipDisplayController.CurrentSource == HeatPanelOf(R()).ToolTips && box.IsActive
                && box.PrimaryToolTip.TooltipLabel.Text == Difficulty.Tooltip(R()) ? 1 : 0;
        };
        Autotest.Commands["rm_tipshot"] = arg => { Screenshot.Capture(arg, keepToolTips: true); Autotest.Wait(1.5); };
        Autotest.Commands["rm_ironman_newgame"] = arg =>
        {
            var rules = GameApp.Rules.CareerMode;
            ShipFile ship = rules.StarterShips[0].Ship;
            int Default<T>(T[] levels, Func<T, bool> isDefault) => Array.FindIndex(levels, l => isDefault(l)) is var i and >= 0 ? i
                : throw new InvalidOperationException("no default difficulty level in career rules");
            var path = new Halfling.IO.AbsolutePath((string)(Paths.SavedGamesFolder / $"HotCargoTest_{arg}.savedgame"));
            var init = new CareerInit(null, TestGalaxy.Index(), Default(rules.CombatDifficultyLevels, l => l.IsDefault),
                Default(rules.EconDifficultyLevels, l => l.IsDefault), Default(rules.CrewScarcityLevels, l => l.IsDefault),
                false, false, false, false, enableIronmanMode: true, path, 12345UL, (ship.ShipName, Ship.LoadBytes(ship.FilePath)));
            if (Autotest.Game is { } old) Halfling.App.Director.PopState(old);
            Halfling.App.Director.PushState(init.CreateGame(Cosmoteer.Game.Multiplayer.SPManager.Create));
            Autotest.Wait(5);
        };
        Autotest.Commands["rm_ironman_save"] = _ => { var run = R(); run.Game.SaveAs(run.Mode.IronmanSavePath); Autotest.Wait(2); };
        RegisterRoute();
    }

    static long BaseTechValue(Run run)
    {
        var (t, s) = (run.T.Tech, run.State);
        return TechModel.Value(GameData.TierValueMaximum(s.PeakTier), t.TechShipFraction, t.TechShipFractionPerGameHour,
            t.TechShipFractionPer100Notoriety, t.PriceStepMinutes, t.NotorietyStep, s.GameSeconds, s.Notoriety);
    }

    static DifficultyRow[] RowsNow(Run run) => Difficulty.Levels(run.Mode)
        .Select(l => run.T.RunModes.Rows(l.Setting).FirstOrDefault(r => r.Level == l.Level) ?? new DifficultyRow { Level = l.Level }).ToArray();

    static (int Ships, int Tier) ExpectedStage(Run run, string stage)
    {
        var r = run.T.Hunters.Stages.Single(s => s.Name == stage);
        var rows = RowsNow(run);
        float progress = run.Progress;
        float shipFactor = rows.Aggregate(1f, (f, row) => f * row.HunterShips);
        int ships = Math.Max(1, (int)MathF.Round(WaveModel.ShipCount(r.ShipCount, r.EarlyScale, progress) * shipFactor, MidpointRounding.AwayFromZero));
        int tier = HunterSpawner.BaseTier(run) + WaveModel.TierOffset(r.TierOffset, r.EarlyTierReduction, progress) + rows.Sum(row => row.HunterTiers);
        return (ships, tier);
    }

    static void CheckLevels(Run run)
    {
        var mode = run.Mode;
        var rules = mode.Rules;
        var (combat, econ, crew) = (mode.CombatDifficulty.ID, mode.EconDifficulty.ID, mode.CrewScarcity.ID);
        foreach (var l in rules.CombatDifficultyLevels) { mode.SetCombatDifficulty(l.ID, confirmed: true); CheckLevel(run, $"combat {l.ID}"); }
        mode.SetCombatDifficulty(combat, confirmed: true);
        foreach (var l in rules.EconDifficultyLevels) { mode.SetEconDifficulty(l.ID, confirmed: true); CheckLevel(run, $"economy {l.ID}"); }
        mode.SetEconDifficulty(econ, confirmed: true);
        foreach (var l in rules.CrewScarcityLevels) { mode.SetCrewScarcity(l.ID, confirmed: true); CheckLevel(run, $"crew {l.ID}"); }
        mode.SetCrewScarcity(crew, confirmed: true);
    }

    static void CheckLevel(Run run, string label)
    {
        var rows = RowsNow(run);
        float heatRate = rows.Aggregate(1f, (f, r) => f * r.HeatRate);
        float techFactor = rows.Aggregate(1f, (f, r) => f * r.TechValue);
        float fees = rows.Aggregate(1f, (f, r) => f * r.ContractFees);
        int units = run.State.FleetTech;
        double heatRatio = run.HeatMultiplier(units) / HeatModel.Multiplier(run.T.Heat.HeatMultiplierByUnits, units);
        Autotest.Check(Math.Abs(heatRatio - heatRate) < 1e-4, $"{label}: heat multiplier x {heatRate:0.###} (actual x {heatRatio:0.###})");
        long baseTech = BaseTechValue(run), tech = run.TechValue();
        long expectedTech = (long)Math.Round(baseTech * (double)techFactor / 100.0, MidpointRounding.AwayFromZero) * 100;
        Autotest.Check(tech == expectedTech, $"{label}: tech value {baseTech} x {techFactor:0.###} = {expectedTech} (actual {tech})");
        int sell = run.Game.Sim.Mode.GetResourceSellRefund(Vaults.TechId, null);
        Autotest.Check(sell == tech, $"{label}: station tech price {tech} (actual {sell})");
        Autotest.Check(Math.Abs(run.Pressure().ContractFees - fees) < 1e-4, $"{label}: contract fee factor {fees:0.###}");
        var stages = run.T.Hunters.Stages.Select(s =>
        {
            var (ships, tier) = ExpectedStage(run, s.Name);
            var r = s;
            float progress = run.Progress;
            int actualShips = run.Pressure().Ships(WaveModel.ShipCount(r.ShipCount, r.EarlyScale, progress));
            int actualTier = HunterSpawner.BaseTier(run) + WaveModel.TierOffset(r.TierOffset, r.EarlyTierReduction, progress) + Difficulty.ExtraHunterTiers(run);
            Autotest.Check(actualShips == ships && actualTier == tier, $"{label}: {s.Name} {ships} ships of tier {tier} (actual {actualShips} of tier {actualTier})");
            return $"{s.Name} {ships}xt{tier}";
        });
        Log.Info($"AUTOTEST RUNMODES level {label}: heat x{heatRate:0.###}, fees x{fees:0.###}, tech x{techFactor:0.###} ({tech}), {string.Join(", ", stages)}");
    }

    static Ui.HeatPanel HeatPanelOf(Run run) =>
        run.Game.Gui.TopLeftHudBox.Children.OfType<Ui.HeatPanel>().SingleOrDefault() ?? throw new InvalidOperationException("no heat panel in the HUD");

    static void CheckPanelTip(Run run)
    {
        string tip = ((Halfling.Gui.Components.ToolTips.IToolTipSource)HeatPanelOf(run).ToolTips).TextProvider.Text;
        Log.Info($"AUTOTEST RUNMODES panel tip: {tip.Replace("\n", " | ")}");
        var m = run.Mode;
        foreach (string level in new[] { m.CombatDifficulty.NameKey.Text, m.EconDifficulty.NameKey.Text, m.CrewScarcity.NameKey.Text })
            Autotest.Check(tip.Contains(level), $"panel tip names the level {level}");
        var p = run.Pressure();
        var factors = new (string Key, bool Changed, object Value)[]
        {
            ("HeatFmt", p.HeatRate != 1f, p.HeatRate), ("ShipsFmt", p.HunterShips != 1f, p.HunterShips),
            ("TiersFmt", p.HunterTiers != 0, p.HunterTiers.ToString("+0;-0", CultureInfo.InvariantCulture)),
            ("FeesFmt", p.ContractFees != 1f, p.ContractFees), ("TechFmt", p.TechValue != 1f, p.TechValue),
        };
        foreach (var (key, changed, value) in factors)
            Autotest.Check(tip.Contains(Difficulty.Fmt(key, value)) == changed, $"panel tip {(changed ? "lists" : "leaves out")} {key} {value}");
        Autotest.Check(tip.Contains(Difficulty.Text("TipNeutral")) == factors.All(f => !f.Changed), "panel tip says 'no change' only when every factor is 1");
    }

    static int LevelsWithoutRow(RunModesTunables t)
    {
        var rules = GameApp.Rules.CareerMode;
        var vanilla = rules.CombatDifficultyLevels.Select(l => (DifficultySetting.Combat, l.ID.ToString()))
            .Concat(rules.EconDifficultyLevels.Select(l => (DifficultySetting.Economy, l.ID.ToString())))
            .Concat(rules.CrewScarcityLevels.Select(l => (DifficultySetting.Crew, l.ID.ToString())));
        var missing = vanilla.Where(v => t.Rows(v.Item1).All(r => r.Level != v.Item2)).ToList();
        foreach (var (setting, level) in missing) Log.Info($"AUTOTEST RUNMODES no row for {setting} level '{level}'");
        return missing.Count;
    }

    static double FeeScale(Run run) => run.Mode.EconDifficulty.MoneyRewardFactor * run.T.Journey.RewardScale * run.Pressure().ContractFees;

    static void FeeCheck(Run run)
    {
        long before = 0, after = 0;
        int offers = 0;
        foreach (var (m, _) in ContractBook.Offers(run.Game.Sim))
        {
            if (ContractBook.Find(run, m) is not { Fee: > 0 } stored) continue;
            run.State.Contracts.Terms.Remove(m.MissionID);
            var rolled = ContractBook.Preview(run, m) ?? throw new InvalidOperationException($"offer {m.MissionID} is no contract after the re-roll");
            before += stored.Fee;
            after += rolled.Fee;
            offers++;
        }
        if (offers == 0) throw new InvalidOperationException("no paid offer in this system");
        _feeRatio = after / (double)before;
        Log.Info($"AUTOTEST RUNMODES fees: {offers} paid offers, stored {before}, re-rolled {after}, ratio {_feeRatio:0.###}");
    }

    static void RegisterRoute()
    {
        Autotest.Commands["rm_route"] = arg =>
        {
            var run = R();
            int Tier(Cosmoteer.GalaxyMap.MapNode n) => run.Mode.GetMapNodeData(n).TierRange?.Min ?? 0;
            var options = run.Game.CurrentMapNode.Connections.Where(n => !run.State.VisitedNodes.Contains(n.UniqueID)).OrderBy(n => n.UniqueID).ToList();
            var next = (arg == "low" ? options.OrderBy(Tier) : options.OrderByDescending(Tier)).FirstOrDefault()
                ?? throw new InvalidOperationException("no unvisited neighbor system");
            Autotest.JumpWhenAllowed(run, next, "rm_route");
        };
    }
}
