using System.Globalization;
using System.Reflection;
using Cosmoteer.Data;
using Cosmoteer.Game.Gui;
using Cosmoteer.Modes.Career.Comms;
using Cosmoteer.Resources;
using Halfling;
using Halfling.Geometry;
using HarmonyLib;
using HotCargo.Core;
using HotCargo.Dev;
using HotCargo.Missions;
using HotCargo.Tech;
using HotCargo.Ui;

namespace HotCargo.Ux;

/// <summary>Autotest commands and fields of the UX area. Test aids only.</summary>
static class UxAutotest
{
    static bool _screenshotPatched;
    static CommWindow? _comms;
    static Cosmoteer.Modes.Career.Missions.Mission? _highlightMarked;

    /// <summary>The comms window that "comms open" opened. Test only.</summary>
    internal static CommWindow OpenComms =>
        _comms ?? throw new InvalidOperationException("no comms window is open; run comms open first");

    static Cosmoteer.Modes.Career.Missions.Mission LatestOfType(Core.Run run, string metatype)
    {
        var id = new ID<Cosmoteer.Modes.Career.Missions.MissionMetatype>(metatype);
        return run.Mode.Missions.LastOrDefault(m => m.MetatypeID.Equals(id)) ?? throw new InvalidOperationException($"no {metatype} mission in the log");
    }

    internal static void Register()
    {
        RegisterAreaCommands();
        RegisterTechWatch();
        // Payment hint: hints shown, and the objective lines of open missions that read the hint (the game's own display lines).
        Autotest.Fields["ux_payment_hints"] = () => PaymentHint.HintsShown;
        Autotest.Fields["ux_payment_lines"] = () =>
        {
            var run = Autotest.RequireRun();
            var lines = new List<Cosmoteer.Modes.Career.Missions.Objectives.Objective.DisplayLine>();
            foreach (var m in run.Mode.Missions) m.GetObjectiveDisplayLines(lines);
            return lines.Count(l => l.Text.Text == UxKit.Text("PaymentHereLine"));
        };
        RegisterMissionSelect();
        RegisterJumpWarnings();
        // uxpick N: presses dialogue key N (1-based) in the frontmost dialogue (event window first, then comms).
        // uxsubmit: presses Enter in the frontmost dialogue: the first active submit button of a page with option rows (UX V15).
        Autotest.Commands["uxsubmit"] = _ => Autotest.Check(DialogueKeys.Submit(), "Enter picked a submit button");
        Autotest.Commands["uxpick"] = arg =>
        {
            int n = int.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
            Autotest.Check(DialogueKeys.Pick(n - 1), $"dialogue key {n} picked an option");
        };
        // supplies: logs the watched supplies and the player ship's fraction of each.
        Autotest.Commands["supplies"] = _ =>
        {
            var ship = TechAutotest.PlayerShip();
            var parts = LowSupplies.Watched(ship.Rules).Select(id =>
                $"{id}={ship.Resources.GetResourceTotal(id)}/{ship.Resources.GetCapacityTotal(id, includeImplicit: true, includeUntyped: false)}");
            Log.Info($"ux: supplies {string.Join(" ", parts)}");
        };
        // wanted: test only. Makes the nearest station's faction want the player, as an attack on it would.
        Autotest.Commands["wanted"] = _ =>
        {
            var run = Autotest.RequireRun();
            run.Mode.SimMode.Wanted.WarTriggeredByPlayer(TechAutotest.NearestStation());
        };
        // Spec 2340. ux_click_marker <metatype ID>: clicks the indicator of the latest mission of that type, through the indicator's own
        // click controller, as a mouse click does. ux_click_area <metatype ID>: the logic of a left-click on empty space at the center
        // of that mission's area (a test cannot press the mouse in space). ux_highlight_mark <metatype ID> remembers that mission; the
        // field ux_highlight_marked is 1 while it is the highlighted one, ux_highlight_shown 1 while the list shows it highlighted.
        Autotest.Commands["ux_click_marker"] = arg =>
        {
            var run = Autotest.RequireRun();
            var m = LatestOfType(run, arg.Trim());
            var poi = run.Game.Sim.Doodads.OfType<Cosmoteer.Simulation.Doodads.POIDoodad>().Where(m.IsPOIAssociated).OrderBy(p => p.UniqueID).FirstOrDefault()
                ?? throw new InvalidOperationException($"the latest {arg.Trim()} mission has no marker in this system");
            var indicator = run.Game.Gui._indicators.FirstOrDefault(kv => kv.Key is Cosmoteer.Simulation.Doodads.POIDoodad.POIIndicatorSource s && s.Doodad == poi).Value;
            if (indicator is not null) indicator.Components.OfType<Halfling.Gui.Components.Input.WidgetClickController>().First().InvokeClicked();
            else
            {
                // The headless sim draws no screen, so it has no indicator widgets. A click on one calls its source's OnClicked.
                Log.Info($"AUTOTEST marker {poi.UniqueID} has no indicator widget (no screen); calling the indicator source's OnClicked");
                new Cosmoteer.Simulation.Doodads.POIDoodad.POIIndicatorSource(poi).OnClicked();
            }
            Autotest.Wait(1);
        };
        Autotest.Commands["ux_click_area"] = arg =>
        {
            var run = Autotest.RequireRun();
            var area = LatestOfType(run, arg.Trim()).Objectives.Select(o => o.GetAreaLocation(run.Game)).FirstOrDefault(c => c is not null)
                ?? throw new InvalidOperationException($"the latest {arg.Trim()} mission has no area in this system");
            MissionHighlight.FromPoint(run, area.Center);
            Autotest.Wait(1);
        };
        // Spec 2341. ux_open_details <metatype ID>: what a left-click on that mission's name in the Nearby Missions list runs (a test
        // cannot click the list). The field ux_details_shown is 1 while the open mission log shows the mission of ux_highlight_mark.
        Autotest.Commands["ux_open_details"] = arg =>
        {
            var run = Autotest.RequireRun();
            MissionDetails.Open(run.Game, LatestOfType(run, arg.Trim()));
            Autotest.Wait(1);
        };
        Autotest.Fields["ux_details_shown"] = () => _highlightMarked is { } m && MissionDetails.Shows(Autotest.RequireRun().Game, m) ? 1 : 0;
        Autotest.Commands["ux_highlight_mark"] = arg => _highlightMarked = LatestOfType(Autotest.RequireRun(), arg.Trim());
        Autotest.Fields["ux_highlight_marked"] = () => _highlightMarked is { } m && MissionHighlight.Current == m ? 1 : 0;
        Autotest.Fields["ux_highlight_shown"] = () => MissionHighlight.ShownInList(Autotest.RequireRun().Game) ? 1 : 0;
        // selectparts: selects every part of the player ship, so the parts card shows the several-parts info.
        Autotest.Commands["selectparts"] = _ =>
        {
            var ship = TechAutotest.PlayerShip();
            ship.Sim.PlayerInput.SelectParts(ship.Parts.ToList());
            var gui = Autotest.RequireRun().Game.Gui.ShipGui;
            Log.Info($"ux: selected {ship.Sim.PlayerInput.SelectedParts.Count} parts; ship gui active={gui.SelfActive} parts card={gui.PartsCard.SelfActive}");
        };
        // partsstate: logs the part selection and the parts card state.
        Autotest.Commands["partsstate"] = _ =>
        {
            var game = Autotest.RequireRun().Game;
            var gui = game.Gui.ShipGui;
            Log.Info($"ux: selected parts {game.Sim.PlayerInput.SelectedParts.Count}, ships {game.Sim.PlayerInput.SelectedShips.Count}; ship gui={gui.SelfActive} parts card={gui.PartsCard.SelfActive} active={gui.PartsCard.IsActive} map={game.MapDisplayFactor}");
        };
        Autotest.Fields["ux_parts_info"] = () => MultiPartInfo.Shown;
        // supplycheck: runs the low supply check now, without the one-second wait.
        Autotest.Commands["supplycheck"] = _ =>
        {
            var run = Autotest.RequireRun();
            LowSupplies.Poll(run.Game, run.Game.Sim, run.T.Ux);
        };
        // commstab trade|dialogue: selects a tab in the comms window that comms open opened (the tab builds on first show).
        Autotest.Commands["commstab"] = arg =>
        {
            var window = OpenComms;
            var tab = arg switch
            {
                "trade" => window._tradeTab,
                "dialogue" => window._dialogueTab,
                _ => throw new InvalidOperationException("commstab needs: trade | dialogue"),
            } ?? throw new InvalidOperationException($"the station has no {arg} tab");
            window._tabs.TabsListBox.SelectedWidget = tab;
        };
        // commsmission: shows the Missions tab of the open comms window. commsselect then picks the offer. Test only.
        Autotest.Commands["commsmission"] = _ =>
        {
            var window = OpenComms;
            window._tabs.TabsListBox.SelectedWidget = window._missionsTab ?? throw new InvalidOperationException(
                $"the station has no missions tab: answers={window.SimMode.WillShipAnswerCall(window.Caller, window.Callee)} missions={window.Callee.AI?.WillProvideMissions(window.Caller)} window active={window.SelfActive}");
        };
        // commsselect [text]: selects the offer whose name contains text; without text, the offer that contract_pick chose. Fails when that offer is not listed.
        Autotest.Commands["commsselect"] = arg => SelectMission(OpenComms, arg);
        // infoscroll comms|log: scrolls the mission info panel of the comms window or the mission log to the bottom (the contract terms).
        Autotest.Commands["infoscroll"] = arg =>
        {
            Halfling.Gui.Widget window = arg switch
            {
                "comms" => OpenComms,
                "log" => Autotest.RequireRun().Mode._missionLog ?? throw new InvalidOperationException("no mission log"),
                _ => throw new InvalidOperationException("infoscroll needs: comms | log"),
            };
            var info = Walk(window).OfType<Cosmoteer.Modes.Career.Missions.MissionsPanel.MissionInfoPanel>().FirstOrDefault(p => p.IsActive)
                ?? throw new InvalidOperationException("no mission info panel is shown");
            info.VerticalScrollBar.Value = info.VerticalScrollBar.MaxValue;
        };
        // missionlog open|close: opens or closes the career log window, as the HUD button does.
        Autotest.Commands["missionlog"] = arg =>
        {
            var mode = Autotest.RequireRun().Mode;
            bool open = mode._missionLog is { SelfActive: true, Parent: not null };
            if ((arg == "open") != open) mode.OnMissionLogClicked(null, EventArgs.Empty);
        };
        // logselect [text]: selects the mission in the open mission log whose name contains text; without text, the mission that contract_pick
        // chose (contract_accept puts it in the log). Fails when that mission is not listed.
        Autotest.Commands["logselect"] = arg =>
            SelectMission(Autotest.RequireRun().Mode._missionLog ?? throw new InvalidOperationException("no mission log; run missionlog open first"), arg);
        // tipshow map|mapcur|station|fame|money|item|text <xml>: shows that tooltip (item: the shown item action button, spec 1111) at a fixed spot, for screenshots. The capture hides hover
        // tooltips, because the real cursor rests somewhere over the hidden window. tipclear removes it.
        Autotest.Commands["tipshow"] = arg =>
        {
            var run = Autotest.RequireRun();
            var parts = arg.Split(' ', 2);
            string text = parts[0] switch
            {
                "map" => run.Mode.GetMapNodeToolTip(NearestOtherNode(run)) ?? "",
                "mapcur" => run.Mode.GetMapNodeToolTip(run.Game.CurrentMapNode) ?? "",
                "station" => run.Game.Sim.Mode.GetShipMouseOverText(TechAutotest.NearestStation()),
                "fame" => Walk(run.Game.Gui.RootWidget).OfType<Cosmoteer.Game.Gui.PlayerFameLabel>().First().ToolTips.TextProvider?.Text ?? "",
                "money" => Walk(run.Game.Gui.RootWidget).OfType<Cosmoteer.Game.Gui.PlayerMoneyLabel>().First().ToolTips.TextProvider?.Text ?? "",
                "item" => Walk(run.Game.Gui.RootWidget).OfType<Events.ItemActionButton>().FirstOrDefault(b => b.SelfActive)?.ToolTips.TextProvider?.Text
                    ?? throw new InvalidOperationException("no item action button shows"),
                "text" when parts.Length == 2 => parts[1],
                // The hover text and the jump window tooltip of the first own ship that stays behind (spec 1562, 1564).
                "jumpship" => run.Game.Sim.Mode.GetShipMouseOverText(run.Game.Sim.Ships.LocalPlayerSignificantShips.OrderBy(s => s.UniqueID)
                    .FirstOrDefault(s => JumpWarnings.Standing(run.Game, s).Reason != StayReason.None) ?? throw new InvalidOperationException("no own ship stays behind")),
                "jumptip" => JumpWarnings.WindowTip(run.Game, FirstStaying(run)),
                _ => throw new InvalidOperationException("tipshow needs: map | mapcur | station | fame | money | item | jumpship | jumptip | text <xml>"),
            };
            TipClear(run.Game.Gui);
            var screen = run.Game.Gui.RootWidget.ScreenRect;
            _tip = new Cosmoteer.Gui.ToolTips.MultiToolTipBox(run.Game.Gui.ToolTipRight);
            run.Game.Gui.AddDropTarget(_tip);
            _tip.SetToolTipSource(new FixedTip(text, new Rect(screen.Width * 0.55f, screen.Height * 0.3f, 1f, 1f)));
            Log.Info($"ux: tooltip {parts[0]}: {text}");
        };
        Autotest.Commands["tipclear"] = _ => TipClear(Autotest.RequireRun().Game.Gui);
        // eventrect: logs the event window rect, to check that it fits its page.
        Autotest.Commands["eventrect"] = _ => Log.Info($"ux: event {Events.EventDialog.Rects}");
        Autotest.Commands["tradehint"] = _ => Log.Info($"ux: trade hint\n{TradeText()}");
        Autotest.Commands["wantedline"] = _ => Log.Info($"ux: wanted line: {WantedTimer.Text(Autotest.RequireRun().Mode)}");

        // Layout checks (the null graphics device of a headless game still lays out the GUI).
        Autotest.Fields["ux_win_centered"] = () => Centered(Ui.CenterPanel.Newest ?? throw new InvalidOperationException("no center panel is open"), "win panel");
        Autotest.Fields["ux_loss_centered"] = () => Centered(
            CareerInfoPatches.GameOver.LossPanel?.TryGetTarget(out var p) == true ? p : throw new InvalidOperationException("no loss panel"), "loss panel");
        Autotest.Fields["ux_trade_overlap"] = TradeOverlaps;
        Autotest.Fields["ux_event_text_numbers"] = () => DialogueKeys.EventTextNumbers();
        Autotest.Fields["ux_parts_xml"] = () => MultiPartInfo.HealthLabel?.TextRenderer.XmlFormatting == true ? 1 : 0;
        Autotest.Fields["ux_damage_hits"] = () => DamagePings.Hits;
        // ux_poll: the damage poll runs now (DamagePings.PollNow).
        Autotest.Commands["ux_poll"] = _ => DamagePings.PollNow(Autotest.RequireRun().Game);
        // UX V8: 1 while any own ship shows the under-fire mark.
        Autotest.Fields["ux_under_fire"] = () => Autotest.RequireRun().Game.Sim.Ships.LocalPlayerShips.Any(DamagePings.UnderFire) ? 1 : 0;
        Autotest.Fields["ux_supply_alerts"] = () => LowSupplies.AlertsShown;
        Autotest.Fields["ux_event_open"] = () => Events.EventDialog.IsShown ? 1 : 0;
        Autotest.Fields["ux_dialogue_picks"] = () => DialogueKeys.Picks;
        Autotest.Fields["ux_trade_hint"] = () => TradeText().Length;
        Autotest.Fields["ux_wanted_line"] = () => WantedTimer.Text(Autotest.RequireRun().Mode).Length;
        Autotest.Fields["ux_comms_open"] = () => CommWindow.IsCommWindowOpen(Autotest.RequireRun().Game) ? 1 : 0;
        Autotest.Fields["ux_watched_battery"] = () => LowSupplies.Watched(TechAutotest.PlayerShip().Rules).Contains(new ID<ResourceRules>("battery")) ? 1 : 0;
        Autotest.Fields["ux_watched_carbon"] = () => LowSupplies.Watched(TechAutotest.PlayerShip().Rules).Contains(new ID<ResourceRules>("carbon")) ? 1 : 0;
    }

    /// <summary>1 when the panel's center is on the screen center (within 2 units) and the panel is inside the screen.</summary>
    static double Centered(Halfling.Gui.Widget panel, string what)
    {
        var r = panel.ScreenRect;
        var screen = panel.Root!.RootWidget.ScreenRect;
        Log.Info($"ux: {what} rect {r} screen {screen}");
        bool inside = r.Left >= screen.Left && r.Right <= screen.Right && r.Top >= screen.Top && r.Bottom <= screen.Bottom;
        return inside && Math.Abs(r.Center.X - screen.Center.X) < 2f && r.Width > 0 ? 1 : 0;
    }

    /// <summary>The number of trade page widgets that the hint box overlaps. Fails when the box has no height.</summary>
    static double TradeOverlaps()
    {
        if (TradeHints.LastBox?.TryGetTarget(out var box) != true || box.Parent?.Widget is not Halfling.Gui.ScrollBox page)
            throw new InvalidOperationException("no trade hint box");
        var b = box.ScreenRect;
        Log.Info($"ux: trade hint box {b}");
        if (!box.IsActive || b.Height < 10f) throw new InvalidOperationException($"the trade hint box is not shown or has no height: {b}");
        int n = 0;
        foreach (var w in page.Children.Concat(page.DockedChildren.Where(d => d != box)))
        {
            var r = w.ScreenRect;
            if (w.IsActive && r.Width > 0 && r.Height > 0 && b.Left < r.Right && r.Left < b.Right && b.Top < r.Bottom && r.Top < b.Bottom)
            {
                Log.Info($"ux: trade hint box overlaps {w.GetType().Name} {r}");
                n++;
            }
        }
        return n;
    }

    static string TradeText() =>
        TradeHints.Last?.TryGetTarget(out var tab) == true ? TradeHints.Text(tab) : throw new InvalidOperationException("no trade tab was opened");

    static Cosmoteer.Gui.ToolTips.MultiToolTipBox? _tip;

    static void TipClear(Cosmoteer.Game.Gui.GameGui gui)
    {
        if (_tip is not null) gui.RemoveDropTarget(_tip);
        _tip = null;
    }

    sealed class FixedTip(string xml, Rect at) : Halfling.Gui.Components.ToolTips.IToolTipSource
    {
        public Halfling.Gui.Components.Text.ITextProvider TextProvider { get; } = new Halfling.Gui.Components.Text.SimpleTextProvider(xml, null);
        public Halfling.Gui.Components.Rects.IRectProvider RectProvider { get; } = new Halfling.Gui.Components.Rects.SimpleRectProvider(at, null);
        public Halfling.Gui.Edges BoundingEdges => Halfling.Gui.Edges.None;
        public void OnAboutToBeDisplayed() { }
    }

    /// <summary>The map node nearest to the current one, for a tooltip of a system that the players have not visited.</summary>
    static Cosmoteer.GalaxyMap.MapNode NearestOtherNode(Core.Run run)
    {
        var here = run.Game.CurrentMapNode;
        return run.Game.Map.Nodes.Where(n => n != here).MinBy(n => n.Location.DistanceSquaredTo(here.Location))
            ?? throw new InvalidOperationException("the map has one node");
    }

    /// <summary>
    /// Selects the listed mission whose name contains the text, or with no text the mission that contract_pick chose. Throws when it is not
    /// listed: a screenshot of another mission would pass silently.
    /// </summary>
    static void SelectMission(Halfling.Gui.Widget window, string text)
    {
        var panel = Walk(window).OfType<Cosmoteer.Modes.Career.Missions.MissionsPanel>().FirstOrDefault()
            ?? throw new InvalidOperationException("no missions panel in the window");
        string listed = string.Join(" | ", panel.Select(i => i.Mission.Name.Text));
        text = text.Trim();
        var item = text.Length > 0
            ? panel.FirstOrDefault(i => i.Mission.Name.Text.Contains(text, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"no listed mission named '{text}'; listed: {listed}")
            : panel.FirstOrDefault(i => i.Mission == (Contracts.ContractsAutotest.PickedForTests ?? throw new InvalidOperationException("no mission name given and no contract_pick before")))
                ?? throw new InvalidOperationException($"the mission that contract_pick chose is not listed; listed: {listed}");
        item.IsSelected = true;
        Log.Info($"ux: selected mission {item.Mission.Name.Text}");
    }

    /// <summary>The missions panel of the open comms window.</summary>
    static Cosmoteer.Modes.Career.Missions.MissionsPanel CommsPanel() =>
        Walk(OpenComms).OfType<Cosmoteer.Modes.Career.Missions.MissionsPanel>().FirstOrDefault()
        ?? throw new InvalidOperationException("no missions panel in the comms window");

    /// <summary>Shown items of the open comms missions list, by kind.</summary>
    static int ListCount(MissionKind kind) => CommsPanel().Count(i => i.SelfActive && MissionSelect.KindOf(i.Mission) == kind);

    internal static void RegisterMissionSelect()
    {
        // missionfilter <All|HotCargo|Chains|Contracts|Vanilla|NoShady>: picks the filter of the open comms missions list, as a click does.
        Autotest.Commands["missionfilter"] = arg =>
        {
            var filter = Enum.Parse<MissionFilter>(arg);
            var list = Walk(CommsPanel()).OfType<Halfling.Gui.DropList>().FirstOrDefault(d => d.ListBox.Children.Count == Enum.GetValues<MissionFilter>().Length)
                ?? throw new InvalidOperationException("the comms missions list has no filter");
            list.ListBox.Children[(int)filter].IsSelected = true;
        };
        foreach (var kind in Enum.GetValues<MissionKind>())
            Autotest.Fields[$"ux_list_{kind.ToString().ToLowerInvariant()}"] = () => ListCount(kind);
        // Items whose right-hand text names jumps (an offer in another system) or a heat change.
        Autotest.Fields["ux_list_heat"] = () => CommsPanel().Count(i => i.SelfActive && i._timeDist.Text?.Contains("hc_heat") == true);
        // 1 when the chain station's badges name its story chain offer (spec 804).
        Autotest.Fields["ux_badge_chain"] = () => StationBadges.For(Chains.ChainsAutotest.TestStationShip(), TechAutotest.PlayerShip()).Contains("hc_mission_HotCargoChain") ? 1 : 0;
        Autotest.Fields["ux_list_icons"] = () => CommsPanel().Count(i => i.SelfActive && i._item.Text?.StartsWith("<image name='hc_mission_", StringComparison.Ordinal) == true);
    }

    static IEnumerable<Halfling.Gui.Widget> Walk(Halfling.Gui.Widget w) => w.GetChainedWidgets(recursive: true).Prepend(w);

    static byte[]? _twinDesign;

    static Cosmoteer.Ships.Ship FirstStaying(Core.Run run) =>
        run.Game.Sim.Ships.LocalPlayerSignificantShips.Where(s => JumpWarnings.PlannedReason(run.Game, s) != StayReason.None)
            .OrderBy(s => JumpWarnings.PlannedReason(run.Game, s) != StayReason.TooBig).ThenBy(s => s.UniqueID).FirstOrDefault()
        ?? throw new InvalidOperationException("no own ship stays behind");

    /// <summary>The vanilla map jump fuel rules that jw_fuelcost scales, by ship rules.</summary>
    static readonly Dictionary<Cosmoteer.Ships.ShipRules, (float PerMass, float PerMassDistance)> BaseFuelRules = new();

    /// <summary>Spec 1569: jump warnings. A copy of the starter ship stands in for a captured ship (the starter ships have no hyperdrive).</summary>
    static void RegisterJumpWarnings()
    {
        // jw_drive notech: single player. Builds a hyperdrive on the own ship without tech, so the tech carrier stays behind (spec 1602).
        Autotest.Commands["jw_drive"] = arg =>
        {
            if (arg != "notech") throw new InvalidOperationException("jw_drive needs: notech");
            var ship = Autotest.RequireRun().Game.Sim.Ships.LocalPlayerSignificantShips.OrderBy(s => s.UniqueID).FirstOrDefault(s => Vaults.ShipTech(s) == 0)
                ?? throw new InvalidOperationException("no own ship without tech; run jw_twin spawn first");
            Factions.FactionsAutotest.BuildDrive(ship);
        };
        // jw_gatejump: single player. Moves every own ship with a working hyperdrive to the relay toward the first unvisited neighbor and
        // orders it to jump. fa_torelay and fa_gatejump act on the lowest ID ship, which is not always the one with the drive.
        Autotest.Commands["jw_gatejump"] = _ =>
        {
            var run = Autotest.RequireRun();
            if (run.IsMultiplayer) throw new InvalidOperationException("jw_gatejump is single player only");
            var sim = run.Game.Sim;
            var ships = sim.Ships.LocalPlayerSignificantShips.Where(s => s.Ftl.HasFtlDrives).OrderBy(s => s.UniqueID).ToList();
            if (ships.Count == 0) throw new InvalidOperationException("no own ship with a working hyperdrive");
            var gate = Factions.FactionsAutotest.Gate();
            foreach (var ship in ships) Autotest.Teleport(ship, Autotest.ClearSpotNear(sim, gate.DetWorldCenter, 700f, ship.WorldBoundingRadius));
            // The relay leaves stasis when a ship comes near it. Ask again each time: the lookup returns a new object then.
            Autotest.WaitFor(() => Factions.FactionsAutotest.Gate().PhysicalShip is not null, 20, "the relay to leave stasis", () =>
            {
                foreach (var ship in ships) Factions.FactionsAutotest.OrderGateJump(ship);
                Log.Info($"AUTOTEST ux: {ships.Count} ships with a hyperdrive ordered to jump");
            });
        };
        // jw_fuelcost <factor>: test only. Scales the vanilla map jump fuel rules of the own ships (1 restores them), so a jump costs more
        // than a drive holds. The rules are shared game data, so a test sets 1 again before it jumps.
        Autotest.Commands["jw_fuelcost"] = arg =>
        {
            float factor = float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
            foreach (var ship in Autotest.RequireRun().Game.Sim.Ships.LocalPlayerSignificantShips)
            {
                var rules = ship.Rules;
                var (perMass, perMassDistance) = BaseFuelRules.TryGetValue(rules, out var b) ? b : BaseFuelRules[rules] = (rules.MapJumpFuelCostPerMass, rules.MapJumpFuelCostPerMassDistance);
                (rules.MapJumpFuelCostPerMass, rules.MapJumpFuelCostPerMassDistance) = (perMass * factor, perMassDistance * factor);
            }
        };
        Autotest.Fields["jw_ready"] = () => Autotest.RequireRun().Game.Sim.Ships.LocalPlayerSignificantShips.Count(s => s.Ftl.IsReadyToJump);
        // jw_twin save|spawn: single player. save keeps the design of the acting ship; spawn adds a crewed copy of it as an own ship nearby.
        Autotest.Commands["jw_twin"] = arg =>
        {
            var run = Autotest.RequireRun();
            if (run.IsMultiplayer) throw new InvalidOperationException("jw_twin is single player only");
            var ship = TechAutotest.PlayerShip();
            if (arg == "save")
            {
                using var stream = new MemoryStream();
                ship.SaveDesign(stream);
                _twinDesign = stream.ToArray();
                return;
            }
            if (arg != "spawn") throw new InvalidOperationException("jw_twin needs: save | spawn");
            var sim = run.Game.Sim;
            var design = _twinDesign ?? throw new InvalidOperationException("run jw_twin save first");
            Cosmoteer.Game.ObjectID id;
            do id = Cosmoteer.Game.ObjectID.NewRandom(sim.Rand); while (!sim.IsObjectIDAvailable(id));
            var twin = Cosmoteer.Ships.Ship.Load(design, "Twin", ship.Metadata.PlayerIndex, spawnWithCrew: true, initializeToMax: true, randSeed: sim.Rand.UInt64(), id: id);
            twin.WorldCenter = Autotest.ClearSpotNear(sim, ship.DetWorldCenter, 400f, ship.WorldBoundingRadius);
            sim.Ships.Add(twin);
            Log.Info($"AUTOTEST ux: twin {twin.UniqueID} drives={twin.Ftl.HasFtlDrives}");
        };
        Autotest.Fields["ux_jump_standing"] = () =>
        {
            var game = Autotest.RequireRun().Game;
            return game.Sim.Ships.LocalPlayerSignificantShips.Count(s => JumpWarnings.Standing(game, s).Reason != StayReason.None);
        };
        Autotest.Fields["ux_jump_toobig"] = () =>
        {
            var game = Autotest.RequireRun().Game;
            return game.Sim.Ships.LocalPlayerSignificantShips.Count(s => JumpWarnings.Standing(game, s).Reason == StayReason.TooBig);
        };
        // The vanilla hover text (the game's own method) of the own ships that carry the stays-behind line.
        Autotest.Fields["ux_jump_hover"] = () =>
        {
            var sim = Autotest.RequireRun().Game.Sim;
            string mark = UxKit.Format("JumpHoverFmt", "");
            return sim.Ships.LocalPlayerSignificantShips.Count(s => sim.Mode.GetShipMouseOverText(s).Contains(mark, StringComparison.Ordinal));
        };
        Autotest.Fields["ux_jump_notices"] = () => JumpWarnings.NoticesShown;
        Autotest.Fields["ux_jump_dialogs"] = () => JumpWarnings.DialogsShown;
        Autotest.Fields["ux_jump_dialog_lines"] = () =>
        {
            var dialog = App.Director.States.OfType<Halfling.Gui.Dialogs.TwoButtonDialog>().LastOrDefault();
            return dialog is null ? -1 : dialog.MessageLabel.Text?.Split('\n').Count(l => l.StartsWith("  ", StringComparison.Ordinal)) ?? 0;
        };
        // jw_strand: screenshots only. Destroys every human ship here and records 4 waiting ships in the nearest other system, like a
        // fleet left behind (spec 1566). Not for game tests: the waiting ships do not exist.
        Autotest.Commands["jw_strand"] = _ =>
        {
            var run = Autotest.RequireRun();
            run.Mode._nodeData[NearestOtherNode(run)].NumFriendlyShips = 4;
            foreach (var ship in run.Game.Sim.Ships.HumanPlayerShips.ToList())
                foreach (var part in ship.Parts.ToList()) part.Health = 0;
        };
        // Spec 2522: the tech that ENGAGE would leave behind now, the map switch dialogs, and jw_switch back: the recall button path
        // (map click or button) to the system the ships came from, through the confirmation.
        Autotest.Fields["ux_jump_techleft"] = () =>
        {
            var run = Autotest.RequireRun();
            return Tech.LeftBehind.Split(run, run.Game.Sim, s => s.IsSignificant && s.IsHumanPlayerShip && s.Ftl.IsReadyToJump).Stays;
        };
        Autotest.Fields["ux_switch_techleft"] = () => Tech.LeftBehind.OnSwitch(Autotest.RequireRun(), Autotest.RequireRun().Game.Sim);
        Autotest.Fields["ux_switch_dialogs"] = () => JumpWarnings.SwitchDialogsShown;
        // Spec 2527: 1 when the open dialog's first button is "Lose the run", 0 for another dialog, -1 without a dialog.
        Autotest.Fields["ux_dialog_lose"] = () =>
            App.Director.States.OfType<Halfling.Gui.Dialogs.TwoButtonDialog>().LastOrDefault() is { } d ? d.Option1Button.Text == UxKit.Text("LoseRunButton") ? 1 : 0 : -1;
        Autotest.Commands["jw_switch"] = arg =>
        {
            if (arg != "back") throw new InvalidOperationException("jw_switch needs: back");
            var run = Autotest.RequireRun();
            var back = run.Game.CurrentMapNode.Connections.FirstOrDefault(n => run.Mode.GetMapNodeData(n).NumFriendlyShips > 0)
                ?? throw new InvalidOperationException("no neighbor system with own ships");
            JumpWarnings.ConfirmSwitchForTest(run.Game, back);
        };
        Autotest.Fields["ux_stranded_loses"] = () => JumpWarnings.StrandedLine(Autotest.RequireRun()) is { } l && l.Contains(UxKit.Text("TechLeftAll"), StringComparison.Ordinal) ? 1 : 0;
        Autotest.Fields["ux_stranded"] = () => JumpWarnings.Stranded(Autotest.RequireRun()) is null ? 0 : 1;
        Autotest.Fields["ux_recalls"] = () => JumpWarnings.RecallsSent;
        Autotest.Fields["ux_ships_here"] = () => Autotest.RequireRun().Game.Sim.Ships.HumanPlayerSignificantShips.Count();
        // jw_jump_split [carrier]: single player. The playtest case (spec 1601): only the own ships without tech jump to the first unvisited
        // neighbor, like a captured ship that jumps alone; the tech carrier stays behind. "carrier": only the ships with tech jump.
        Autotest.Commands["jw_jump_split"] = arg =>
        {
            var run = Autotest.RequireRun();
            if (run.IsMultiplayer) throw new InvalidOperationException("jw_jump_split is single player only");
            bool carrier = arg.Trim() switch { "" => false, "carrier" => true, _ => throw new InvalidOperationException("jw_jump_split needs: nothing | carrier") };
            var ships = run.Game.Sim.Ships.HumanPlayerSignificantShips.ToList();
            var jumpers = ships.Where(s => Tech.Vaults.ShipTech(s) > 0 == carrier).ToList();
            if (jumpers.Count == 0 || jumpers.Count == ships.Count) throw new InvalidOperationException("jw_jump_split needs ships with and without tech");
            var next = run.Game.CurrentMapNode.Connections.FirstOrDefault(n => !run.State.VisitedNodes.Contains(n.UniqueID))
                ?? throw new InvalidOperationException("no unvisited neighbor system");
            Log.Info($"AUTOTEST ux: {jumpers.Count} of {ships.Count} ships jump to {next.Name} (carrier jumps: {carrier})");
            Autotest.WaitFor(() => !run.Game.IsGameSavingBlocked, 30, "game saving to be allowed", () =>
                run.Game.JumpToNode(next, doFtlAnimation: false, jumpers)
                    .ContinueWith(t => Log.Error("AUTOTEST jw_jump_split failed", t.Exception), TaskContinuationOptions.OnlyOnFaulted));
        };
        // jw_engage: the ENGAGE click of the jump window (FtlJumpGui.OnJumpClicked, through the jump dialog patch).
        Autotest.Commands["jw_engage"] = _ => Autotest.RequireRun().Game.Gui.FtlJumpGui.OnJumpClicked(null, EventArgs.Empty);
        // jw_answer yes|no: presses a button of the jump dialog, like the player.
        Autotest.Commands["jw_answer"] = arg =>
        {
            var dialog = App.Director.States.OfType<Halfling.Gui.Dialogs.TwoButtonDialog>().LastOrDefault() ?? throw new InvalidOperationException("no jump dialog");
            (arg == "yes" ? dialog.Option1Button : dialog.Option2Button).ClickController.InvokeClicked();
        };
        // line_confirm: sets the jump destination to a closed choice (the vanilla input) and logs the ENGAGE dialog text.
        Autotest.Commands["line_confirm"] = _ =>
        {
            var run = Autotest.RequireRun();
            var dest = Journey.Lockdown.Choices(run, run.Game.CurrentMapNode).FirstOrDefault(n => Journey.Lockdown.Closed(run, n))
                ?? throw new InvalidOperationException("no closed choice");
            run.Game.NetManager.EnqueueInput(new Cosmoteer.Game.Multiplayer.MPInputs.MPSetDestinationMapNodeInput(dest, playLocalSound: false));
            Autotest.WaitFor(() => run.Game.DestinationMapNode.Confirmed == dest, 10, "the jump destination", () =>
                Log.Info($"AUTOTEST LINE confirm: {JumpWarnings.DialogText(run.Game, JumpWarnings.JumpLines(run.Game)).Replace('\n', ' ')}"));
        };
        Autotest.Fields["line_confirm_lines"] = () =>
        {
            var run = Autotest.RequireRun();
            return JumpWarnings.JumpLines(run.Game).Count(l => l == Journey.Lockdown.ConfirmLine(run, run.Game.DestinationMapNode.Confirmed));
        };
    }

    static void RegisterAreaCommands()
    {
        // ping own | ping space <dx> <dy>: a ping from this machine like an Alt + left click (spec 1500): on its first own ship, or at
        // that offset from the ship in space. Fields: live pings, pings on a human ship's center, ping indicators in the sim.
        Autotest.Commands["ping"] = arg =>
        {
            var game = Autotest.RequireRun().Game;
            var own = game.Sim.Ships.LocalPlayerShips.OrderBy(s => s.UniqueID).FirstOrDefault() ?? throw new InvalidOperationException("no own ship");
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            switch (p)
            {
                case ["own"]: Ping.SendForTest(game, own, default); break;
                case ["space", var dx, var dy]:
                    Ping.SendForTest(game, null, own.WorldCenter + new Vector2(float.Parse(dx, CultureInfo.InvariantCulture), float.Parse(dy, CultureInfo.InvariantCulture)));
                    break;
                default: throw new InvalidOperationException("ping needs: own | space dx dy");
            }
        };
        Autotest.Fields["ping_count"] = () => Ping.Count;
        Autotest.Fields["ping_on_ship"] = () => Ping.OnHumanShips(Autotest.RequireRun().Game.Sim);
        Autotest.Fields["ping_indicators"] = () => Cosmoteer.Simulation.ObjectIndicatorSource.GetAllInScene(Autotest.RequireRun().Game.Sim).OfType<Ping.PingIndicator>().Count();
        ScreenSize.RegisterCommands();
        // render on|off: draw while minimized, for screenshots (windowed test slots, scripts/screens.sh; headless slots have no graphics).
        // "on" also closes the vanilla Steam notice: test slots run with --nosteam, and the notice would cover every screenshot.
        Autotest.Commands["render"] = arg =>
        {
            if (!_screenshotPatched)
            {
                Screenshot.Register(new Harmony(Mod.HarmonyId + ".screenshot"));
                _screenshotPatched = true;
            }
            Screenshot.SetForceRender(arg != "off");
            if (arg == "off") return;
            string steamNotice = Cosmoteer.Localization.Strings.GetText("Misc/SteamNotInitialized");
            foreach (var dialog in App.Director.States.OfType<Halfling.Gui.Dialogs.OneButtonDialog>().Where(d => d.MessageLabel.Text == steamNotice).ToList())
                App.Director.PopState(dialog);
        };
        Autotest.Commands["screenshot"] = arg => { Screenshot.Capture(arg); Autotest.Wait(1.5); };
        // ux <Field> on|off|<number>|<enum name>: sets one UxTunables field for this run (before/after screenshots, thresholds in tests).
        Autotest.Commands["ux"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2) throw new InvalidOperationException("ux needs: Field on|off|number");
            var field = typeof(UxTunables).GetField(parts[0], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                ?? throw new InvalidOperationException($"unknown ux field '{parts[0]}'");
            object value = field.FieldType == typeof(bool) ? parts[1] switch
                {
                    "on" => true,
                    "off" => false,
                    _ => throw new InvalidOperationException($"ux field '{parts[0]}' needs on or off"),
                }
                : field.FieldType == typeof(float) ? float.Parse(parts[1], CultureInfo.InvariantCulture)
                : field.FieldType.IsEnum ? Enum.Parse(field.FieldType, parts[1], ignoreCase: true)
                : throw new InvalidOperationException($"ux field '{parts[0]}' has type {field.FieldType.Name}");
            field.SetValue(Autotest.RequireRun().T.Ux, value);
        };
        // damage F: test only, single player. Sets every second part of the first own ship to health fraction F.
        Autotest.Commands["damage"] = arg =>
        {
            var run = Autotest.RequireRun();
            if (run.IsMultiplayer) throw new InvalidOperationException("damage is single player only");
            float f = float.Parse(arg, CultureInfo.InvariantCulture);
            var ship = run.Game.Sim.Ships.LocalPlayerShips.FirstOrDefault() ?? throw new InvalidOperationException("no own ship");
            int i = 0;
            foreach (var part in ship.Parts.ToList())
                if (i++ % 2 == 0) part.Health = Math.Max(1, (int)(part.Rules.MaxHealth * f));
        };
        // win: test only. Ends the run as won with 4 delivered units; the win sets the real score (the real path is a Buyer delivery).
        Autotest.Commands["win"] = _ =>
        {
            var run = Autotest.RequireRun();
            run.State.DeliveredUnits = 4; // determinism: autotest win command sets delivered units before Run.Win
            run.Win(Cosmoteer.Localization.Strings.GetText("HotCargoJourney/WinReason"));
        };
        Autotest.Commands["lose"] = arg => Autotest.RequireRun().Lose(arg.Length > 0 ? arg : "The last Tech Vault was destroyed.");
        // ux_enemy_fired: test only, single player. Every enemy of the first own ship counts as having fired now (the vanilla
        // WeaponManager.LastWeaponFireTime), so damage counts as a hit (DamagePings) without a slow real fight.
        Autotest.Commands["ux_enemy_fired"] = _ =>
        {
            var run = Autotest.RequireRun();
            if (run.IsMultiplayer) throw new InvalidOperationException("ux_enemy_fired is single player only");
            var sim = run.Game.Sim;
            var own = sim.Ships.LocalPlayerShips.FirstOrDefault() ?? throw new InvalidOperationException("no own ship");
            var enemies = sim.Ships.Where(s => !s.IsJunk && s.IsEnemiesWith(own)).ToList();
            if (enemies.Count == 0) throw new InvalidOperationException("no enemy ship");
            foreach (var e in enemies) e.Weapons.LastWeaponFireTime = sim.LogicalTime;
        };
        // select: selects the first own ship, so the ships card shows its info row.
        Autotest.Commands["select"] = _ =>
        {
            var sim = Autotest.RequireRun().Game.Sim;
            sim.PlayerInput.SelectSingleShip(sim.Ships.LocalPlayerShips.FirstOrDefault() ?? throw new InvalidOperationException("no own ship"));
        };
        // deselect: no own ship is selected, so the ships card and the ship tool buttons hide.
        Autotest.Commands["deselect"] = _ => Autotest.RequireRun().Game.Sim.PlayerInput.ClearSelectedShips();
        // commsbox open|close: opens or closes the comms toolbox (the list of ships to hail), like the comms button. It needs a selected ship.
        Autotest.Commands["commsbox"] = arg => Autotest.RequireRun().Mode._commsBtn.IsSelected = arg.Trim() switch
        {
            "open" => true,
            "close" => false,
            _ => throw new InvalidOperationException("commsbox needs: open | close"),
        };
        Autotest.Commands["closepanel"] = _ => CenterPanel.CloseAll();
        // comms open|contract|chain|close: opens a comms window from the first own ship to the nearest trading station
        // (contract: the station of the offer that contract_pick chose; chain: the test chain's station), or closes it.
        // comms_fit: 1 when at least one Hot Cargo comms page is open and every one is on the screen and shows its whole page or its scroll bar (spec 816).
        Autotest.Fields["comms_fit"] = () => CommsHail.PageFit() is var (open, fit) && open > 0 && fit == open ? 1 : 0;
        // comms_scroll <amount>: scrolls every open Hot Cargo comms page (spec 816), like the mouse wheel. Down is positive.
        Autotest.Commands["comms_scroll"] = arg =>
        {
            if (CommsHail.ScrollOpenPages(float.Parse(arg, CultureInfo.InvariantCulture)) == 0)
                throw new InvalidOperationException("no open comms window with a Hot Cargo page");
        };
        Autotest.Commands["comms"] = arg =>
        {
            var game = Autotest.RequireRun().Game;
            switch (arg)
            {
                case "open" or "contract" or "chain":
                    if (_comms is not null) throw new InvalidOperationException("a comms window is already open");
                    var callee = arg switch
                    {
                        "contract" => Contracts.ContractsAutotest.PickedStationForTests(),
                        "chain" => Chains.ChainsAutotest.TestStationShip(),
                        _ => TechAutotest.NearestStation(),
                    };
                    _comms = new CommWindow(game, TechAutotest.PlayerShip(), callee);
                    game.Gui.FloatingWindows.AddChild(_comms);
                    break;
                case "close":
                    (_comms ?? throw new InvalidOperationException("no comms window is open")).Unparent();
                    _comms = null;
                    break;
                default: throw new InvalidOperationException("comms needs: open | contract | chain | close");
            }
        };
        Autotest.Commands["map"] = arg => { var r = Autotest.RequireRun(); r.Game.ShowMap = arg != "off"; };
        // camera <x> <y> <size>: test only. The sim camera stops following ships, centers on the world point and zooms to fit a
        // square of that size (for whole-system screenshots).
        // mapfocus: test only. Opens the galaxy map and centers it on the current system (vanilla MapNode.FocusCamera).
        Autotest.Commands["mapfocus"] = _ => { Autotest.RequireRun().Game.CurrentMapNode.FocusCamera(playSound: false); Autotest.Wait(3); };
        Autotest.Commands["camera"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length != 3) throw new InvalidOperationException("camera needs: x y size");
            float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
            var view = Autotest.RequireRun().Game.Sim.Camera.ViewController;
            view.ClearFocus(clearFramesOfReferenceAndRotation: true);
            view.FRLocation = new Vector2(F(p[0]), F(p[1]));
            view.ZoomToFit(new Vector2(F(p[2]), F(p[2])), instant: true);
        };

        // kill: test only, single player. Destroys every part of the first own ship.
        Autotest.Commands["kill"] = _ =>
        {
            var run = Autotest.RequireRun();
            if (run.IsMultiplayer) throw new InvalidOperationException("kill is single player only");
            var ship = run.Game.Sim.Ships.LocalPlayerShips.FirstOrDefault() ?? throw new InvalidOperationException("no own ship");
            foreach (var part in ship.Parts.ToList()) part.Health = 0;
        };
        Autotest.Fields["ux_stage_alerts"] = () => HeatPanel.AlertsShown;
        Autotest.Fields["ux_ship_alerts"] = () => ShipAlerts.Shown;
        Autotest.Commands["uxlog"] = _ =>
        {
            var sim = Autotest.RequireRun().Game.Sim;
            Log.Info($"ux: tracked={ShipAlerts.TrackedCount} local=[{string.Join(", ", sim.Ships.LocalPlayerShips.Select(s => $"{s.Metadata.PlainShipName} parts={s.Parts.Count} can={s.Commands.CanExecuteCommands} exists={s.ExistsInSim(sim)}"))}]");
        };
        Autotest.Fields["ux_panel"] = () => Autotest.RequireRun().T.Ux.HeatPanel ? 1 : 0;
        Autotest.Fields["ux_integrity"] = () =>
        {
            var ship = Autotest.RequireRun().Game.Sim.Ships.LocalPlayerShips.FirstOrDefault() ?? throw new InvalidOperationException("no own ship");
            return ShipIntegrity.Of(ship);
        };
    }

    /// <summary>
    /// Fields for each kind (from the enum): watch_&lt;kind&gt; (units) and watch_focus_&lt;kind&gt; (the FocusStep of its first line, -1 without a line).
    /// Command watch_click &lt;kind&gt;: the click on the first line of that kind.
    /// </summary>
    static void RegisterTechWatch()
    {
        static Run R() => Autotest.RequireRun();
        static WatchLine First(WatchKind k) => TechWatch.Lines(R()).FirstOrDefault(l => l.Kind == k);
        foreach (var kind in Enum.GetValues<WatchKind>())
        {
            string name = kind.ToString().ToLowerInvariant();
            Autotest.Fields["watch_" + name] = () => TechWatch.Lines(R()).Where(l => l.Kind == kind).Sum(l => l.Units);
            Autotest.Fields["watch_focus_" + name] = () => TechWatch.Lines(R()).Any(l => l.Kind == kind) ? (int)MissionFocus.Step(R().Game, First(kind).Target) : -1;
        }
        Autotest.Fields["watch_lines"] = () => TechWatch.Lines(R()).Count;
        Autotest.Fields["watch_alarms"] = () => TechWatch.Alarms;
        Autotest.Fields["watch_design_alarms"] = () => TechWatch.DesignAlarms;
        Autotest.Commands["watch_click"] = arg =>
        {
            var kind = Enum.Parse<WatchKind>(arg.Trim(), ignoreCase: true);
            var line = TechWatch.Lines(R()).FirstOrDefault(l => l.Kind == kind);
            if (line.Text is null) throw new InvalidOperationException($"no tech watch line of kind {kind}");
            MissionFocus.Focus(R().Game, line.Target);
            Log.Info($"AUTOTEST watch click {kind}: {line.Text}");
        };
    }
}
