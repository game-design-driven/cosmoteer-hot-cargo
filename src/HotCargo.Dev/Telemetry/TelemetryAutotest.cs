using System.Globalization;
using Cosmoteer;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Simulation.Stasis;
using Halfling;
using Halfling.Geometry;
using Halfling.Gui.Dialogs;
using HotCargo.Core;
using HotCargo.Dev;

namespace HotCargo.Telemetry;

/// <summary>Autotest commands and fields for the Telemetry area (TELEMETRY.md).</summary>
internal static class TelemetryAutotest
{
    static Halfling.Gui.TextEditField? _textBox;
    static readonly DateTime ProcessStartUtc = System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime();

    internal static void Register()
    {
        Autotest.Commands["telename"] = arg => TelemetryArea.Label = arg;
        SelfProfile.AddAutotest();
        FrameProbe.AddAutotest();
        Autotest.Fields["tele_active"] = () => Session.Current is null ? 0 : 1;
        Autotest.Fields["tele_events"] = () => Interlocked.Read(ref Stats.Events);
        Autotest.Fields["tele_dropped"] = () => Interlocked.Read(ref Stats.Dropped);
        Autotest.Fields["tele_nested_dropped"] = () => Interlocked.Read(ref Stats.NestedDropped);
        Autotest.Fields["tele_overhead_ms"] = () => Stats.Ms(Interlocked.Read(ref Stats.OverheadTicks));
        Autotest.Fields["tele_overhead_pct"] = TelemetryArea.OverheadPct;
        Autotest.Fields["tele_trace_missing"] = () => Stats.TraceMissing;
        Autotest.Fields["tele_trace_patched"] = () => Stats.TracePatched;
        foreach (var a in TimeUse.All) Autotest.Fields[$"tele_time_{TimeUse.Name(a)}"] = () => Session.Current?.SessionUse(a) ?? -1;
        foreach (var p in RealTimeUse.All) Autotest.Fields[$"tele_real_{RealTimeUse.Name(p)}"] = () => Session.Current?.SessionReal(p) ?? -1;
        Autotest.Fields["tele_design_applies"] = () => Session.Current?.SessionApplies ?? -1;
        Autotest.Commands["teleeditor"] = arg =>
        {
            var ship = Tech.TechAutotest.PlayerShip();
            ship.Sim.PlayerInput.SelectSingleShip(ship);
            Autotest.RequireRun().Game.Gui.ShipGui.BuildButton.IsSelected = arg switch
            {
                "on" => true,
                "off" => false,
                _ => throw new InvalidOperationException($"teleeditor needs on or off, not '{arg}'"),
            };
        };
        Autotest.Fields["tele_relay_pending"] = () => Session.Current is { } rs ? Relay.Pending(rs, closedOnly: false) : -1;
        Autotest.Fields["tele_relay_pending_closed"] = () => Session.Current is { } rs ? Relay.Pending(rs, closedOnly: true) : -1;
        Autotest.Fields["tele_relay_received"] = () => Relay.ReceivedBytes;
        Autotest.Fields["tele_relay_copies"] = () => Relay.CheckCopies().Good;
        Autotest.Fields["tele_relay_bad"] = () => Relay.CheckCopies().Bad;
        Autotest.Commands["telerelaychunk"] = arg => Relay.TestChunkBytes = int.Parse(arg, CultureInfo.InvariantCulture);
        Autotest.Commands["teleflush"] = _ => Autotest.WaitForWork(() => TelemetryWriter.PendingCount == 0, 10, "telemetry flush", () => Autotest.Wait(1.5));
        Autotest.Commands["telesnap"] = arg => (Session.Current ?? throw new InvalidOperationException("no telemetry session")).Snapshot(Autotest.Game!.Sim, arg.Length > 0 ? arg : "test");
        Autotest.Commands["telecount"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3) throw new InvalidOperationException("telecount needs: event op n");
            var s = Session.Current ?? throw new InvalidOperationException("no telemetry session");
            int count = CountEvents(Path.GetDirectoryName(s.FilePath)!, s.RunId, parts[0]);
            double n = double.Parse(parts[2], CultureInfo.InvariantCulture);
            bool ok = parts[1] switch { ">=" => count >= n, "<=" => count <= n, "==" => count == n, ">" => count > n, "<" => count < n, _ => throw new InvalidOperationException($"unknown op {parts[1]}") };
            Autotest.Check(ok, $"telemetry {parts[0]} count {parts[1]} {parts[2]} (actual {count})");
        };
        Autotest.Commands["damagehostiles"] = arg =>
        {
            var run = Autotest.RequireRun();
            if (run.IsMultiplayer) throw new InvalidOperationException("damagehostiles is single player only");
            float fraction = float.Parse(arg, CultureInfo.InvariantCulture);
            var sim = run.Game.Sim;
            var center = SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ship");
            int n = 0;
            foreach (var ship in sim.Ships.ToList())
            {
                if (Session.Side(ship) is not ("hunter" or "hostile") || ship.DetWorldCenter.DistanceTo(center) > 6000) continue;
                foreach (var part in ship.Parts.ToList()) part.Health = Math.Max(1, (int)(part.Rules.MaxHealth * fraction));
                n++;
            }
            Log.Info($"AUTOTEST damagehostiles {fraction}: {n} ships");
        };
        Autotest.Commands["wrecks"] = arg =>
        {
            var sim = Autotest.RequireRun().Game.Sim;
            int count = int.Parse(arg, CultureInfo.InvariantCulture);
            var center = SimQueries.FleetCenter(sim) ?? throw new InvalidOperationException("no player ship");
            for (int i = 0; i < count; i++)
            {
                var pick = GameApp.Rules.BuiltinShips.GetRandomMatchingShip(sim.Rand, tier: new Range<int>(1, 4))
                    ?? throw new InvalidOperationException("no built-in ship for a wreck");
                var near = center + Vector2.FromAngle(i * 2.4f) * (2500f + 2000f * sim.Rand.Single());
                var loc = Autotest.ClearSpotNear(sim, near, 0f, 150f);
                new StasisShipSpawner(sim, pick.ID, loc, SpawnedShipFeatures.None, sim.Rand.UInt64()) { ObjectAllegiance = -3 }.Spawn(sim);
            }
            Log.Info($"AUTOTEST wrecks: {count} derelict ships");
        };
        Autotest.Commands["shieldplayers"] = arg =>
        {
            if (Autotest.RequireRun().IsMultiplayer && Autotest.SimPlayer is null)
                throw new InvalidOperationException("shieldplayers in co-op needs \"mp\" (it changes the sim)");
            TestShield.On = arg != "off";
            Log.Info($"AUTOTEST shieldplayers {TestShield.On}");
        };
        Autotest.Commands["crewkill"] = arg =>
        {
            if (Autotest.RequireRun().IsMultiplayer && Autotest.SimPlayer is null)
                throw new InvalidOperationException("crewkill in co-op needs \"mp\" (it changes the sim)");
            int player = int.Parse(arg, CultureInfo.InvariantCulture);
            var sim = Autotest.RequireRun().Game.Sim;
            var crew = sim.Ships.HumanPlayerShips.Where(s => s.Metadata.PlayerIndex == player).OrderBy(s => s.UniqueID)
                .SelectMany(s => s.Crew.Assigned).ToList();
            if (crew.Count == 0) throw new InvalidOperationException($"player {player} has no crew on its ships");
            foreach (var soul in crew) soul.Kill(Cosmoteer.Crew.DeathCause.Fire);
            Log.Info($"AUTOTEST crewkill {player}: {crew.Count} crew");
        };
        Autotest.Fields["crew_mine"] = () =>
        {
            var game = Autotest.RequireRun().Game;
            return game.Sim.Ships.HumanPlayerShips.Where(s => s.Metadata.PlayerIndex == game.LocalPlayerIndex).Sum(s => s.Crew.Assigned.Count);
        };
        Autotest.Commands["shieldhunters"] = arg =>
        {
            if (Autotest.RequireRun().IsMultiplayer && Autotest.SimPlayer is null)
                throw new InvalidOperationException("shieldhunters in co-op needs \"mp\" (it changes the sim)");
            TestShield.Hunters = arg != "off";
            Log.Info($"AUTOTEST shieldhunters {TestShield.Hunters}");
        };
        Autotest.Commands["teleactivity"] = _ =>
        {
            var s = Session.Current ?? throw new InvalidOperationException("no telemetry session");
            var sim = Autotest.RequireRun().Game.Sim;
            var queues = string.Join("; ", sim.Ships.HumanPlayerSignificantShips.Select(sh => sh.OptionalConstructionManager is { } cm
                ? $"{sh.Metadata.PlainShipName}: adds {cm.QueuedPartConstructions.Count} (rebuild {cm.QueuedPartConstructions.Count(q => q.IsRepair)}, blocked {cm.BlockedPartConstructions.Count}), repairs {cm.QueuedPartRepairs.Count}, jobs [{string.Join(",", sh.Crew.Assigned.Select(c => c.Job is Cosmoteer.Ships.Crew.Jobs.ResourceTransferJob rj ? $"Transfer:{rj.TradeType}" : c.Job?.GetType().Name).Where(n => n is not null and not "IdleJob"))}]"
                : $"{sh.Metadata.PlainShipName}: no construction manager"));
            Log.Info($"AUTOTEST teleactivity {ActivitySignalsReader.Read(s, sim)} | {queues}");
        };
        Autotest.Commands["telerepair"] = _ => Playthrough.QueueRepair(
            Autotest.RequireRun().Game.Sim.Ships.LocalPlayerShips.FirstOrDefault() ?? throw new InvalidOperationException("no own ship"), (_, _) => { });
        Autotest.Commands["telemove"] = arg =>
        {
            var game = Autotest.RequireRun().Game;
            var ship = game.Sim.Ships.LocalPlayerShips.FirstOrDefault() ?? throw new InvalidOperationException("no own ship");
            var to = ship.DetWorldCenter + Vector2.FromAngle(0f) * float.Parse(arg, CultureInfo.InvariantCulture);
            var move = new Cosmoteer.Ships.Commands.MoveCommand(ship, ship.Commands.AllocLocalCommandID(), to, null, Cosmoteer.Ships.Commands.CollisionAvoidanceFlags.All, isTentative: false);
            game.NetManager.EnqueueInput(new Cosmoteer.Game.Multiplayer.MPInputs.MPEnqueueCommandsInput(move, append: false, playLocalSound: false));
        };
        Autotest.Commands["telenote"] = arg =>
        {
            var parts = arg.Split(' ', 2);
            var d = PlaytestNotes.OpenDialog;
            switch (parts[0])
            {
                case "shot": PlaytestNotes.NextTestShot = PlaytestNotes.TestShot(Session.Current ?? throw new InvalidOperationException("no telemetry session")); break;
                case "open": PlaytestNotes.Open(Autotest.RequireRun()); break;
                case "type": (d ?? throw new InvalidOperationException("no note dialog")).TextEditField.Text = parts.Length > 1 ? parts[1] : ""; break;
                case "save" or "cancel":
                    var dialog = d ?? throw new InvalidOperationException("no note dialog");
                    dialog.Response = parts[0] == "save" ? TwoButtonTextEntryDialog.DialogResponse.Option1 : TwoButtonTextEntryDialog.DialogResponse.Option2;
                    App.Director.PopState(dialog);
                    break;
                default: throw new InvalidOperationException("telenote needs: shot | open | type <text> | save | cancel");
            }
        };
        Autotest.Fields["tele_positions_objects"] = () => MissionPositions.LastObjects;
        Autotest.Fields["telenote_open"] = () => PlaytestNotes.OpenDialog is null ? 0 : 1;
        Autotest.Fields["telenote_can_open"] = () => PlaytestNotes.CanOpen(Autotest.RequireRun()) ? 1 : 0;
        Autotest.Commands["telenote_textbox"] = arg =>
        {
            var gui = Autotest.RequireRun().Game.Gui;
            if (arg == "on")
            {
                _textBox ??= new Halfling.Gui.TextEditField(Halfling.Gui.TextEditField.Style.SingleLine) { BlockOtherInputWhileFocused = true };
                if (_textBox.Parent is null) gui.RootWidget.AddChild(_textBox);
                _textBox.FocusController.RequestFocus();
            }
            else if (_textBox is not null)
            {
                _textBox.FocusController.RelinquishFocus();
                gui.RootWidget.Children.Remove(_textBox);
            }
        };
        Autotest.Commands["telenote_stale"] = _ => PlaytestNotes.AppendLive(Tele.Json(w =>
        {
            w.WriteStartObject();
            w.WriteString("e", "note");
            w.WriteString("text", "a note of an older game");
            w.WriteNumber("local_player", Autotest.RequireRun().Game.LocalPlayerIndex);
            w.WriteString("wall_utc", "2000-01-01T00:00:00.0000000Z");
            w.WriteNull("screenshot");
            w.WriteEndObject();
        }));
        Autotest.Fields["telenote_live_own"] = () => LiveNotes(own: true);
        Autotest.Fields["telenote_live_others"] = () => LiveNotes(own: false);
        Autotest.Fields["telenote_unsent"] = () => Relay.UnsentNoteCount;
        Autotest.Fields["tele_relay_pending_shots"] = () => Session.Current is { } rs ? Relay.Pending(rs, closedOnly: false, RelayFile.NoteShot) : -1;
        Autotest.Fields["telenote_host_shots"] = () => HostShots();
        Autotest.Fields["tele_relay_crashes"] = () => Directory.Exists(Relay.PlayersFolder)
            ? Directory.GetFiles(Relay.PlayersFolder, "*.jsonl", SearchOption.AllDirectories).Sum(f => CountIn(f, "\"e\":\"crash\""))
            : 0;
        Autotest.Commands["telecrash"] = _ => CrashRecord.Record(new InvalidOperationException("autotest crash"));
        Autotest.Commands["telestats"] = _ =>
            Log.Info($"TELEMETRY STATS events={Interlocked.Read(ref Stats.Events)} bytes={Interlocked.Read(ref Stats.Bytes)} dropped={Interlocked.Read(ref Stats.Dropped)} " +
                     $"overhead_ms={Stats.Ms(Interlocked.Read(ref Stats.OverheadTicks)):0.0} frames={Perf.SessionFrames} frame_ms={Perf.SessionFrameMs:0} " +
                     $"overhead_pct_wall={TelemetryArea.OverheadPct():0.000} real_s={Session.Current?.RealSeconds:0.0} ticks={Perf.SessionTicks} tick_ms={Perf.SessionTickMs:0} " +
                     $"writer_ms={Stats.Ms(Interlocked.Read(ref Stats.WriterTicks)):0.0} trace_patched={Stats.TracePatched} trace_missing={Stats.TraceMissing} " +
                     $"missing=[{string.Join(", ", Trace.MissingMethods)}] file={Session.Current?.FilePath}");
    }

    static List<System.Text.Json.JsonElement> LiveLines()
    {
        if (!File.Exists(PlaytestNotes.LivePath)) return [];
        var lines = new List<System.Text.Json.JsonElement>();
        foreach (string l in File.ReadLines(PlaytestNotes.LivePath))
        {
            using var doc = System.Text.Json.JsonDocument.Parse(l);
            var r = doc.RootElement.Clone();
            var wall = DateTime.Parse(r.GetProperty("wall_utc").GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            if (wall >= ProcessStartUtc) lines.Add(r);
        }
        return lines;
    }

    static int LiveNotes(bool own)
    {
        int me = Autotest.RequireRun().Game.LocalPlayerIndex;
        return LiveLines().Count(r => (r.GetProperty("local_player").GetInt32() == me) == own);
    }

    static int HostShots()
    {
        int me = Autotest.RequireRun().Game.LocalPlayerIndex;
        return LiveLines().Count(r =>
            r.GetProperty("local_player").GetInt32() != me && r.TryGetProperty("screenshot", out var shot) && shot.ValueKind == System.Text.Json.JsonValueKind.String
            && new FileInfo(Path.Combine(Relay.NotesFolder, shot.GetString()!)) is { Exists: true, Length: > 0 });
    }

    static int CountEvents(string dir, string runId, string name) =>
        Directory.GetFiles(dir, runId + "__*.jsonl").Sum(file => CountIn(file, $"\"e\":\"{name}\""));

    static int CountIn(string file, string needle)
    {
        int count = 0;
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line) if (line.Contains(needle, StringComparison.Ordinal)) count++;
        return count;
    }
}
