using System.Globalization;
using Cosmoteer.Game.Multiplayer.MPInputs;
using Cosmoteer.Localization;
using Cosmoteer.Ships;
using Cosmoteer.Ships.Commands;
using Cosmoteer.Simulation;
using Halfling.Geometry;
using Halfling.Gui;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Hunters;

namespace HotCargo.ShipAi;

/// <summary>Autotest commands and fields for the ShipAi area (spec 400 to 427).</summary>
internal static class ShipAiAutotest
{
    static int _shipIndex;
    static string? _shipName;
    static Ship? _loadedDesign;
    /// <summary>formation_block: the edge-to-edge gap between the ships that it places.</summary>
    const float BlockGap = 100f;
    static Dictionary<Cosmoteer.Game.ObjectID, (string Text, bool Auto)>? _snapshot;

    static SimRoot Sim() => Autotest.RequireRun().Game.Sim;

    static Ship TestShip()
    {
        var own = OwnShips();
        if (_shipName is { } name)
            return own.FirstOrDefault(s => s.Metadata.PlainShipName == name) ?? throw new InvalidOperationException($"no own ship named '{name}'");
        if (_shipIndex >= own.Count) throw new InvalidOperationException($"no own ship {_shipIndex}; the player has {own.Count}");
        return own[_shipIndex];
    }

    static List<Ship> OwnShips()
    {
        int player = Autotest.ActingPlayerIndex;
        return Sim().Ships.HumanPlayerShips.Where(s => s.Commands.IsCommandableBy(player)).OrderBy(s => s.UniqueID).ToList();
    }

    static ShipTactics Tactics() => ShipTactics.Of(TestShip()) ?? throw new InvalidOperationException("the test ship has no tactics");

    internal static string DesignPath(string name)
    {
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException($"bad design name '{name}'");
        string dir = Path.Combine(Mod.ModRoot, "testships");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, name + ".ship.png");
    }

    static string RowsText(string arg) =>
        arg == "clear" ? "" : Enum.TryParse<Preset>(arg, out var p) && !char.IsDigit(arg[0]) ? ShipAiModel.Encode(ShipAiModel.PresetRows(p)) : arg;

    internal static void Register()
    {
        Autotest.Fields["tactics_rows"] = () => ShipTactics.Of(TestShip())?.Rows.Count ?? 0;
        Autotest.Fields["tactics_auto"] = () => ShipTactics.Of(TestShip()) is { Auto: true } ? 1 : 0;
        Autotest.Fields["tactics_hash"] = () => ShipAiModel.StableHash(ShipTactics.Of(TestShip())?.Text ?? "");
        Autotest.Fields["tactics_target_row"] = () => Tactics().TargetRow;
        Autotest.Fields["tactics_move_row"] = () => Tactics().MoveRow;
        Autotest.Fields["tactics_matched"] = () => Tactics().Matched;
        Autotest.Fields["tactics_waiting"] = () => Tactics().Waiting ? 1 : 0;
        Autotest.Fields["tactics_evals"] = () => ShipAiController.Evaluations;
        Autotest.Fields["tactics_held"] = () => TestShip().Weapons.Count(w => !w.HasPermissionToFire());
        Autotest.Fields["tactics_weapons"] = () => TestShip().Weapons.Count();
        Autotest.Fields["tactics_aimed"] = () => AimedParts().Count;
        Autotest.Fields["tactics_aimed_not_weapons"] = () => AimedParts().Count(k => !k.Contains(PartKind.Weapon));
        Autotest.Fields["tactics_aimed_not_engines"] = () => AimedParts().Count(k => !k.Contains(PartKind.Thruster));
        Autotest.Fields["tactics_unheld"] = () => TestShip().Weapons.Count() - (Tactics().Held?.Count ?? 0);
        Autotest.Fields["tactics_cmd"] = () =>
        {
            var c = TestShip().Commands.CurConfirmedCommand;
            int kind = c switch { null => 0, AttackCommand => 1, MoveCommand => 2, FollowCommand => 3, FtlLocalJumpCommand => 4, _ => 5 };
            return c?.UniqueID.PlayerID is not null ? -kind : kind;
        };
        Autotest.Fields["tactics_follow_radius"] = () => (TestShip().Commands.CurConfirmedCommand as AttackCommand)?.EdgeToEdgeFollowRadius ?? -1;
        Autotest.Fields["tactics_target"] = () =>
        {
            if (Tactics().Target is not { } id) return -1;
            var hunters = HunterSpawner.Hunters(Sim()).ToList();
            if (hunters.Count < 2) return 0;
            if (hunters.MaxBy(HunterOrders.HealthFraction)!.UniqueID == id) return 1;
            return hunters.MinBy(HunterOrders.HealthFraction)!.UniqueID == id ? 2 : 0;
        };
        Autotest.Fields["tactics_editor"] = () => TacticsEditor.IsOpen ? 1 : 0;
        Autotest.Fields["tactics_facing_row"] = () => Tactics().FacingRow;
        Autotest.Fields["tactics_trade_row"] = () => Tactics().TradeRow;
        Autotest.Fields["tactics_face"] = () => TestShip().Commands.CurConfirmedCommand is AttackCommand { RotationTarget: not null, Rotation: { } r }
            ? ((int)MathF.Round(((float)r + (float)TestShip().FlightDirection) * 180f / MathF.PI) % 360 + 360) % 360 : -999;
        Autotest.Fields["tactics_terms"] = () => ShipTactics.Of(TestShip())?.Rows.Sum(r => r.Terms.Length) ?? 0;
        Autotest.Fields["tactics_presets"] = () => TacticsPresets.Load().Count;
        Autotest.Commands["tactics_presets_reset"] = _ => TacticsPresets.Reset();
        Autotest.Commands["tactics_select"] = arg =>
        {
            var input = Sim().PlayerInput;
            if (arg == "none") input.SelectShips([]);
            else input.SelectShips(Sim().Ships.HumanPlayerShips.Where(s => s.Commands.IsCommandableByLocalPlayer).ToList());
        };
        Autotest.Fields["tactics_card_single"] = () => CardField(p => (p.Single, p.SingleState));
        Autotest.Fields["tactics_card_multi"] = () => CardField(p => (p.Multi, p.MultiState));
        Autotest.Commands["tactics_card_update"] = _ => Autotest.RequireRun().Game.Gui.ShipGui.ShipsCard.OnUpdatingUIState(null, EventArgs.Empty);
        Autotest.Commands["tactics_card_click"] = _ => ShipAiArea.CardButton.Click();
        Autotest.Fields["design_rows"] = () => _loadedDesign is null ? -1 : ShipTactics.Of(_loadedDesign)?.Rows.Count ?? 0;
        Autotest.Fields["design_hash"] = () => ShipAiModel.StableHash(_loadedDesign is null ? "" : ShipTactics.Of(_loadedDesign)?.Text ?? "");
        Autotest.Fields["design_auto"] = () => _loadedDesign is not null && ShipTactics.Of(_loadedDesign) is { Auto: true } ? 1 : 0;
        Autotest.Fields["design_parts"] = () => _loadedDesign?.BlueprintParts.Count ?? -1;
        Autotest.Fields["ship_parts"] = () => TestShip().BlueprintParts.Count;

        Autotest.Commands["tactics_ship"] = arg =>
        {
            bool index = int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out _shipIndex);
            _shipName = index ? null : arg;
        };
        Autotest.Commands["tactics"] = arg =>
        {
            var ship = TestShip();
            Sim().RequireGame().NetManager.EnqueueInput(TacticsInput.Rows(ship, RowsText(arg), ShipTactics.Of(ship)?.Auto ?? false));
            Autotest.Wait(1);
        };
        Autotest.Commands["tacticsauto"] = arg =>
        {
            var ship = TestShip();
            Sim().RequireGame().NetManager.EnqueueInput(TacticsInput.Rows(ship, ShipTactics.Of(ship)?.Text ?? "", arg != "off"));
            Autotest.Wait(1);
        };
        Autotest.Fields["tactics_any_auto"] = () => Sim().Ships.HumanPlayerShips.Count(s => ShipTactics.Of(s) is { Auto: true });
        Autotest.Commands["expecttacticsany"] = arg =>
        {
            string want = RowsText(arg);
            var have = Sim().Ships.HumanPlayerShips.OrderBy(s => s.UniqueID).Select(s => ShipTactics.Of(s)?.Text ?? "").ToList();
            Autotest.Check(have.Contains(want), $"a human ship has tactics '{want}' (have: {string.Join(" | ", have)})");
        };
        Autotest.Commands["tactics_snapshot"] = _ =>
        {
            _snapshot = Sim().Ships.HumanPlayerShips.Where(s => ShipTactics.Of(s) is not null)
                .ToDictionary(s => s.UniqueID, s => (ShipTactics.Of(s)!.Text, ShipTactics.Of(s)!.Auto));
            Log.Info($"AUTOTEST tactics snapshot: {string.Join(" | ", _snapshot.Select(kv => $"{kv.Key} auto={kv.Value.Auto} {kv.Value.Text}"))}");
        };
        Autotest.Fields["tactics_snapshot_kept"] = () => SnapshotShips().Count(x => x.Same);
        Autotest.Fields["tactics_snapshot_changed"] = () => SnapshotShips().Count(x => !x.Same);
        Autotest.Commands["expecttactics"] = arg =>
        {
            string want = RowsText(arg), have = ShipTactics.Of(TestShip())?.Text ?? "";
            Autotest.Check(want == have, $"tactics are '{want}' (have '{have}')");
        };
        Autotest.Commands["expectdesign"] = arg =>
        {
            var design = _loadedDesign ?? throw new InvalidOperationException("no loaddesign yet");
            string want = RowsText(arg), have = ShipTactics.Of(design)?.Text ?? "";
            Autotest.Check(want == have, $"design tactics are '{want}' (have '{have}')");
        };
        Autotest.Commands["shipai"] = arg => Autotest.SetField(Autotest.RequireRun().T.ShipAi, arg);
        Autotest.Commands["tactics_manual"] = _ =>
        {
            var ship = TestShip();
            var to = ship.DetWorldCenter + Vector2.FromAngle(ship.DetRotation) * 400f;
            var move = new MoveCommand(ship, ship.Commands.AllocLocalCommandID(), to, null, CollisionAvoidanceFlags.All, isTentative: false);
            Sim().RequireGame().NetManager.EnqueueInput(new MPEnqueueCommandsInput(move, append: false, playLocalSound: false));
        };
        Autotest.Fields["formation_followers"] = () => OwnShips().Count(s => s.Commands.CurConfirmedCommand is FollowCommand { FollowAngle: not null });
        Autotest.Fields["formation_min_gap"] = () =>
        {
            var own = OwnShips();
            float min = float.PositiveInfinity;
            for (int i = 0; i < own.Count; i++)
                for (int j = i + 1; j < own.Count; j++) min = Math.Min(min, HunterOrders.EdgeDistance(own[i], own[j]));
            return float.IsPositiveInfinity(min) ? -1 : min;
        };
        Autotest.Commands["formation_block"] = arg =>
        {
            if (Autotest.RequireRun().IsMultiplayer) throw new InvalidOperationException("formation_block is single player only");
            var own = OwnShips();
            var lead = own[0];
            var enemy = (lead.Commands.CurConfirmedCommand as AttackCommand)?.Target
                ?? Sim().Ships.AllShips.Where(e => lead.IsEnemiesWith(e) && !e.IsJunk).MinBy(e => HunterOrders.EdgeDistance(lead, e))
                ?? throw new InvalidOperationException("no enemy to block");
            var blocker = own[int.Parse(arg, CultureInfo.InvariantCulture)];
            // The target can turn before the next AI tick. A blocker near the leader stays on the line through a wider turn.
            var from = lead.DetWorldCenter;
            var dir = (enemy.DetWorldCenter - from).Normalize();
            float ahead = lead.WorldBoundingRadius + blocker.WorldBoundingRadius + BlockGap;
            float enemyEdge = from.DistanceTo(enemy.DetWorldCenter) - enemy.WorldBoundingRadius;
            if (ahead + blocker.WorldBoundingRadius + BlockGap > enemyEdge)
                throw new InvalidOperationException($"the enemy is too near to block: its hull starts {enemyEdge:0} from the leader, the blocker needs {ahead + blocker.WorldBoundingRadius + BlockGap:0}");
            Autotest.Teleport(blocker, from + dir * ahead);
            // The other own ships go behind the leader, so none of them overlaps the blocker and pushes it off the line.
            float behind = lead.WorldBoundingRadius + BlockGap;
            foreach (var other in own.Where(s => s != lead && s != blocker))
            {
                behind += other.WorldBoundingRadius;
                Autotest.Teleport(other, from - dir * behind);
                behind += other.WorldBoundingRadius + BlockGap;
            }
            Log.Info($"AUTOTEST formation_block: leader {lead.UniqueID} at {from}, enemy {enemy.Metadata.PlainShipName} at {enemy.DetWorldCenter}, " +
                     $"blocker {blocker.UniqueID} at {from + dir * ahead}");
        };
        Autotest.Commands["formation_squeeze"] = arg =>
        {
            if (Autotest.RequireRun().IsMultiplayer) throw new InvalidOperationException("formation_squeeze is single player only");
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            var own = OwnShips();
            var (a, b) = (own[p[0]], own[p[1]]);
            Autotest.Teleport(b, a.DetWorldCenter + new Vector2(a.WorldBoundingRadius + b.WorldBoundingRadius + 10f, 0f));
        };
        Autotest.Commands["tactics_ally"] = _ =>
        {
            var run = Autotest.RequireRun();
            if (run.IsMultiplayer) throw new InvalidOperationException("tactics_ally is single player only");
            var sim = run.Game.Sim;
            var first = sim.Ships.HumanPlayerShips.Where(s => s.IsLocalPlayerShip).MinBy(s => s.UniqueID) ?? throw new InvalidOperationException("no own ship");
            using var stream = new MemoryStream();
            first.SaveDesign(stream);
            var ally = Ship.Load(stream.ToArray(), first.Metadata.PlainShipName + " II", first.Metadata.PlayerIndex, builtByPlayer: true, randSeed: 777UL);
            int own = sim.Ships.HumanPlayerShips.Count(s => s.IsLocalPlayerShip);
            ally.WorldCenter = Autotest.ClearSpotNear(sim, first.DetWorldCenter, own * (first.WorldBoundingRadius * 2f + 300f), ally.WorldBoundingRadius);
            sim.Ships.Add(ally);
            ally.InitializeToMax();
            Log.Info($"AUTOTEST tactics ally {ally.Metadata.PlainShipName} id={ally.UniqueID} human={ally.IsHumanPlayerShip}");
            Autotest.Wait(1);
        };
        Autotest.Commands["savedesign"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string path = DesignPath(parts[0]);
            var ship = TestShip();
            if (parts.Length > 1 && parts[1] == "png")
            {
                ship.SaveDesignAs(path, dialogOnError: false, out bool error);
                if (error) throw new InvalidOperationException($"SaveDesignAs failed: {path}");
            }
            else
            {
                using var file = File.Create(path);
                ship.SaveDesign(file);
            }
            Log.Info($"AUTOTEST saved design {path} ({new FileInfo(path).Length} bytes)");
        };
        Autotest.Commands["loaddesign"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            _loadedDesign?.Dispose();
            var run = Autotest.RequireRun();
            run.Test.ShipTacticsVanillaRead = parts.Length > 1 && parts[1] == "vanilla";
            try { _loadedDesign = Ship.Load(DesignPath(parts[0]), blueprintsOnly: true); }
            finally { run.Test.ShipTacticsVanillaRead = false; }
            Log.Info($"AUTOTEST loaded design {parts[0]}: parts={_loadedDesign.BlueprintParts.Count} tactics='{ShipTactics.Of(_loadedDesign)?.Text}'");
        };
        Autotest.Commands["loadreplace"] = arg =>
        {
            var ship = TestShip();
            using var prototype = Ship.Load(DesignPath(arg), blueprintsOnly: true);
            using var update = ShipUpdateInfo.Alloc(ship);
            update.CopyBlueprintsFromShip(prototype);
            Autotest.Wait(1);
        };
        Autotest.Commands["tactics_editor"] = arg => TacticsEditor.TestCommand(Autotest.RequireRun(), TestShip(), arg, DesignPath);
        Autotest.Commands["tactics_damage"] = arg =>
        {
            if (Autotest.RequireRun().IsMultiplayer) throw new InvalidOperationException("tactics_damage is single player only");
            float f = float.Parse(arg, CultureInfo.InvariantCulture);
            foreach (var part in TestShip().Parts.ToList()) part.Health = Math.Max(1, (int)(part.Rules.MaxHealth * f));
        };
        Autotest.Commands["tactics_strings"] = _ =>
        {
            var keys = Enum.GetNames<Cond>().SelectMany(n => new[] { "Cond_" + n, "Desc_" + n })
                .Concat(Enum.GetNames<Value>().SelectMany(n => new[] { "Value_" + n, "Desc_" + n }))
                .Concat(Enum.GetNames<Act>().SelectMany(n => new[] { "Act_" + n, "Desc_" + n }))
                .Concat(Enum.GetNames<Group>().Select(n => "Group_" + n))
                .Concat(Enum.GetNames<Unit>().Select(n => "Unit" + n + "Fmt"))
                .Concat(Enum.GetNames<StationPick>().Select(n => "Station_" + n))
                .Concat(Enum.GetNames<Preset>().Select(n => "Preset_" + n))
                .Concat(Enum.GetNames<PartKind>().Select(n => "PartKind_" + n))
                .Concat(Enum.GetNames<ShipClass>().Select(n => "ShipClass_" + n))
                .Concat(Enum.GetNames<GuardWho>().Select(n => "GuardWho_" + n))
                .Concat(Enum.GetNames<Side>().Select(n => "Side_" + n));
            var missing = keys.Where(k => !Strings.TryGetText("HotCargoShipAi/" + k, out _)).ToList();
            Autotest.Check(missing.Count == 0, $"tactics strings exist (missing: {string.Join(", ", missing)})");
        };
        Autotest.Commands["tactics_log"] = arg =>
        {
            var ship = TestShip();
            var t = ShipTactics.Of(ship);
            Log.Info($"AUTOTEST TACTICS {arg}: ship={ship.Metadata.PlainShipName} auto={t?.Auto} waiting={t?.Waiting} target={t?.TargetRow} move={t?.MoveRow} " +
                     $"matched={t?.Matched} cmd={ship.Commands.CurConfirmedCommand?.GetType().Name} health={HunterOrders.HealthFraction(ship):0.00} text='{t?.Text}'");
        };
    }

    static int CardField(Func<ShipAiArea.CardButton.Pair, (Button Button, CardState? State)> button)
    {
        var card = Autotest.RequireRun().Game.Gui.ShipGui.ShipsCard;
        if (!ShipAiArea.CardButton.Buttons.TryGetValue(card, out var pair)) throw new InvalidOperationException("the ships card has no AI buttons");
        var (b, state) = button(pair);
        if (!b.IsActive) return -1;
        return (int)(state ?? throw new InvalidOperationException("the AI card button shows, but has no state yet"));
    }

    static IEnumerable<(Ship Ship, bool Same)> SnapshotShips()
    {
        var snap = _snapshot ?? throw new InvalidOperationException("no tactics_snapshot yet");
        foreach (var ship in Sim().Ships.HumanPlayerShips.OrderBy(s => s.UniqueID))
            if (snap.TryGetValue(ship.UniqueID, out var want))
            {
                var t = ShipTactics.Of(ship);
                bool same = t is not null && t.Text == want.Text && t.Auto == want.Auto;
                if (!same) Log.Info($"AUTOTEST tactics snapshot: {ship.UniqueID} has auto={t?.Auto} '{t?.Text}', was auto={want.Auto} '{want.Text}'");
                yield return (ship, same);
            }
    }

    static List<HashSet<PartKind>> AimedParts()
    {
        var ship = TestShip();
        if (Tactics().Target is not { } id) return [];
        var result = new List<HashSet<PartKind>>();
        foreach (var w in ship.Weapons)
            if (w.ExplicitTargets.CurConfirmedTarget is { Target: Cosmoteer.Ships.Parts.Part p } c && c.UniqueID.PlayerID is null && p.Ship?.UniqueID == id)
                result.Add(ShipAiController.KindsOf(p.Rules));
        return result;
    }
}
