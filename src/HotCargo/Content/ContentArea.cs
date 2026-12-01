using System.Globalization;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.Localization;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Simulation;
using Halfling.Random;
using HarmonyLib;
using HotCargo.Core;
using HotCargo.Dev;

namespace HotCargo.Content;

/// <summary>
/// Entry point of the Content area (spec 77): mission content as C# that the game compiles from the content folder of every enabled
/// mod. Register adds the generic test commands (spec 2668); the load runs after the rules and the ship designs load.
/// </summary>
public static class ContentArea
{
    public static void Register()
    {
        Autotest.Fields["content_errors"] = () => ContentRuntime.Problems.Count(p => !p.Contains(": warning ", StringComparison.Ordinal));
        Autotest.Fields["content_warnings"] = () => ContentRuntime.Problems.Count(p => p.Contains(": warning ", StringComparison.Ordinal));
        Autotest.Fields["content_missions"] = () => ContentRuntime.All.Count;
        // content_problems: logs every content problem of the load.
        Autotest.Commands["content_problems"] = _ =>
        {
            foreach (string p in ContentRuntime.Problems) Log.Info($"AUTOTEST content problem: {p}");
        };

        // content_fixture <name> | <error text>: checks one bad story of tests/content (spec 2667); the check must report an error with the text.
        Autotest.Commands["content_fixture"] = arg =>
        {
            var parts = arg.Split('|', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2) throw new InvalidOperationException("content_fixture <name> | <error text>");
            var problems = ContentRuntime.CheckFixture(parts[0]);
            foreach (string p in problems) Log.Info($"AUTOTEST content fixture {parts[0]}: {p}");
            Autotest.Check(problems.Any(p => p.StartsWith("error", StringComparison.Ordinal) && p.Contains(parts[1], StringComparison.Ordinal)), $"content fixture {parts[0]} reports an error with '{parts[1]}'");
        };
        Autotest.Fields["ms_offers"] = () => Missions.MissionArea.Offers(Sim()).Count(m => ContentRuntime.All.Any(p => p.Metatype == m.MetatypeID.ToString()));
        // Accepted content missions that run. 0 before the accept: a co-op script waits on it without an error.
        Autotest.Fields["ms_active"] = () => Newest() is { Completion: CompletionState.InProgress } ? 1 : 0;
        Autotest.Fields["ms_step"] = () => Objective().CurrentTrack.StepIndex;
        Autotest.Fields["ms_state"] = () => Objective().StepsState switch { CompletionState.Completed => 1, CompletionState.Failed => 2, _ => 0 };
        Autotest.Fields["ms_spawned"] = () => Objective().Spawns.Sum(s => s.Ships.Count(a => a.IsAlive));
        // Ships of the newest content mission that are loaded in the sim. A new spawn can wait in stasis for some ticks (alive, not loaded),
        // so a co-op script waits on this before a command that acts on the ships.
        Autotest.Fields["ms_loaded"] = () => Objective().Spawns.Sum(s => s.Ships.Count(a => a.TargetShip is not null));
        Autotest.Fields["ms_paid"] = () => Objective().PayFired.Count;
        // Money that the mission itself still holds (vanilla mission rewards, the contract bonus among them, spec 102).
        Autotest.Fields["ms_mission_money"] = () => Objective() is not null && _lastMission is { } m ? m.Rewards.Sum(r => r.GetRewardSortValue(Cosmoteer.Modes.Career.Missions.Rewards.Reward.SortValueType.Money, m.Game)) : 0;
        // The first live chance on the objective line, as a whole percent (spec 974).
        Autotest.Fields["ms_chance"] = () => Objective().FirstChancePercent(Autotest.RequireRun().Game);
        // 1 when the objective line, formatted the way the vanilla mission log formats it, holds a percent (a live chance token).
        Autotest.Fields["ms_shown"] = () =>
        {
            var game = Autotest.RequireRun().Game;
            var lines = new List<Objective.DisplayLine>();
            Objective().CurrentTrack.GetDisplayLinesImpl(lines, game, CompletionState.InProgress);
            return lines.Count > 0 && Strings.KeyStringFmt("Objectives/InProgressFmt", lines[0].Text).Text.Contains('%') ? 1 : 0;
        };
        // Spec 38: the risk chance of the newest content mission (its risk roll, as the mission list shows it), as a whole percent; -1: no risk roll.
        Autotest.Fields["ms_risk"] = () => Objective().Mission is { } m && ContentObjective.RiskOf(m) is { } risk ? ContentRuntimeModel.Percent(risk) : -1;
        // ms_collect: flies to the offering station and collects the pay of the newest content mission (its CollectPay step).
        Autotest.Commands["ms_collect"] = _ => Missions.MissionArea.CollectAt(Objective().Mission ?? _lastMission ?? throw new InvalidOperationException("no content mission"));
        // ms_offer <id> [nonebula]: spawns the offer of a content mission now, at the system center, with the sim random source.
        // nonebula: its spawns ignore their nebula rules (the start system has no storm).
        Autotest.Commands["ms_offer"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            ContentRuntime.SpawnOffer(Sim(), Find(parts[0]), new FastRand(Sim().Rand.UInt64()), default, anyNebula: parts is [_, "nonebula"]);
            Autotest.Wait(2);
        };
        // ms_accept <id>: accepts the first offer of the content mission in this system.
        Autotest.Commands["ms_accept"] = arg => Missions.MissionArea.AcceptOffer(Find(arg).Metatype);
        // ms_force <id> [nonebula]: ms_offer, then ms_accept.
        Autotest.Commands["ms_force"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            ContentRuntime.SpawnOffer(Sim(), Find(parts[0]), new FastRand(Sim().Rand.UInt64()), default, anyNebula: parts is [_, "nonebula"]);
            Missions.MissionArea.AcceptOffer(Find(parts[0]).Metatype);
        };
        // ms_focus: spec 2292, what a click on the line of the running content step shows (Missions.FocusStep: 0 none, 1 galaxy map,
        // 2 ship, 3 marker, 4 place).
        Autotest.Fields["ms_focus"] = () =>
        {
            var o = Objective();
            var game = Sim().RequireGame();
            return o.CurrentRun(Sim()) is { } run && run.Focus(o.Context(o.CurrentTrack, game)) is { } f ? (int)Missions.MissionFocus.Step(game, f) : 0;
        };
        // ms_age <minutes>: the newest content mission's offer becomes older (a growing chance rises).
        Autotest.Commands["ms_age"] = arg => Objective().Age(double.Parse(arg, CultureInfo.InvariantCulture) * 60.0);
        // ms_when hit|miss [outcome]: the side and outcome of the next roll of any content mission.
        Autotest.Commands["ms_when"] = arg =>
        {
            var parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool hit = parts[0] switch { "hit" => true, "miss" => false, _ => throw new InvalidOperationException("ms_when hit|miss [outcome]") };
            ContentObjective.Forced = (hit, parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0);
        };
        // ms_step: single player. Finishes the running step the way a player would: flies the ship to the place, or removes the ships to defeat.
        Autotest.Commands["ms_step"] = _ => Objective().TestStep(Sim());
        // ms_defeat <spawn>: single player. Removes the loaded ships of a spawn of the newest content mission (also a vanilla Defeat step's target).
        Autotest.Commands["ms_defeat"] = arg => Objective().TestDefeat(Sim(), arg);
        // ms_always on|off: every content board offer spawns in each system that generates from now on (its gates still hold).
        Autotest.Commands["ms_always"] = arg => ContentRuntime.AlwaysOffer = arg.Trim() switch
        {
            "on" => true,
            "off" => false,
            _ => throw new InvalidOperationException("ms_always on|off"),
        };
        // ms_use <id>: later ms_* commands and fields act on the newest accepted mission with this content ID ("any": the newest of all).
        Autotest.Commands["ms_use"] = arg =>
        {
            _use = arg.Trim() == "any" ? null : Find(arg).Handle.FullId;
            _last = null;
            Objective();
        };
        // ms_goto: single player. The first human ship flies to the running step's place (it does not finish the step).
        Autotest.Commands["ms_goto"] = _ =>
        {
            var o = Objective();
            var run = o.CurrentRun(Sim()) ?? throw new InvalidOperationException($"{o.Content}: no running content step");
            var at = run.Where(o.Context(o.CurrentTrack, Sim().RequireGame())) ?? throw new InvalidOperationException($"{o.Content}: the running step has no place");
            var player = Sim().Ships.HumanPlayerSignificantShips.OrderBy(s => s.UniqueID).First();
            Autotest.Teleport(player, Autotest.ClearSpotNear(Sim(), at, 100f, player.WorldBoundingRadius));
        };
        // ms_m_<measure>: a measure of the running step of the newest content mission (StepRun.Measure: held, done, fired, ...).
        Autotest.FieldPrefixes["ms_m_"] = name =>
        {
            var o = Objective();
            var run = o.CurrentRun(Sim()) ?? throw new InvalidOperationException($"{o.Content}: no running content step");
            return run.Measure(o.Context(o.CurrentTrack, Sim().RequireGame()), name)
                ?? throw new InvalidOperationException($"{o.Content}: the running step {run.GetType().Name} has no measure '{name}'");
        };
        // ms_offers_<id>: offers of one content mission in this system.
        Autotest.FieldPrefixes["ms_offers_"] = id => Missions.MissionArea.Offers(Sim()).Count(m => m.MetatypeID.ToString() == Find(id).Metatype);
        // ms_active_<id>: accepted missions of one content ID that run.
        Autotest.FieldPrefixes["ms_active_"] = id => Autotest.RequireRun().Mode.Missions.Count(m => m.MetatypeID.ToString() == Find(id).Metatype && m.Completion == CompletionState.InProgress);
        // ms_line: logs the objective line of the newest content mission.
        Autotest.Commands["ms_line"] = _ =>
        {
            var game = Autotest.RequireRun().Game;
            var lines = new List<Objective.DisplayLine>();
            Objective().CurrentTrack.GetDisplayLinesImpl(lines, game, CompletionState.InProgress);
            Log.Info($"AUTOTEST content line: '{(lines.Count > 0 ? lines[0].Text.Text : "")}'");
        };
    }

    static SimRoot Sim() => Autotest.RequireRun().Game.Sim;


    /// <summary>The newest content objective that a test command saw. A mission that pays at the site leaves the log when it ends.</summary>
    static ContentObjective? _last;

    static Cosmoteer.Modes.Career.Missions.Mission? _lastMission;

    /// <summary>The content ID that ms_use picked, or null for any.</summary>
    static string? _use;

    /// <summary>The newest accepted content objective of the picked ID.</summary>
    static ContentObjective? Newest(bool running = false)
    {
        var found = new List<ContentObjective>();
        foreach (var m in Autotest.RequireRun().Mode.Missions)
            foreach (var o in m.Objectives) o.GetObjectives(found);
        return found.LastOrDefault(o => (_use is null || o.Content == _use) && (!running || o.StepsState == CompletionState.InProgress));
    }

    static ContentObjective Objective()
    {
        // A mission whose steps run wins (not one that only waits for its pay); else the last one stays, also after it ended and left
        // the log (a failed mission leaves at once).
        _last = Newest(running: true) is { } running ? running
            : _last ?? Newest() ?? throw new InvalidOperationException(_use is null ? "no accepted content mission" : $"no accepted content mission {_use}");
        _lastMission = _last.Mission ?? _lastMission;
        return _last;
    }

    /// <summary>
    /// Spec 2678: ms_loot_&lt;hulk kind&gt; (the loot hulls of that kind in this system) and ms_loot_cargo_&lt;hulk kind&gt; (the units of
    /// their value cargo). Added after the rules load, because the hulk kinds are rules.
    /// </summary>
    static void AddLootFields()
    {
        foreach (var kind in Events.Hulks.Kinds)
        {
            string id = kind.ID;
            var cargo = kind.Loot.Where(l => !string.IsNullOrEmpty(l.ValueCargo)).Select(l => new ID<Cosmoteer.Resources.ResourceRules>(l.ValueCargo)).Distinct().ToList();
            List<Cosmoteer.Ships.Ship> Hulls() =>
                [.. Autotest.RequireRun().State.Events.Hulks.Where(h => h.Value.Kind == id).Select(h => Sim().Ships[h.Key]).OfType<Cosmoteer.Ships.Ship>()];
            Autotest.Fields[$"ms_loot_{id}"] = () => Hulls().Count;
            Autotest.Fields[$"ms_loot_cargo_{id}"] = () => Hulls().Sum(s => cargo.Sum(r => Events.FleetHold.Stored(s, r)));
        }
    }

    /// <summary>A mission by its full ID or its short ID.</summary>
    static ContentRuntime.MissionPlan Find(string id) =>
        ContentRuntime.TryPlan(id) ?? ContentRuntime.All.SingleOrDefault(p => p.Handle.Id == id) ?? throw new InvalidOperationException($"no content mission '{id}'");

    /// <summary>After the game applies the mods to its rules and after the ship designs (spec 2652), before anything reads the rules hash.</summary>
    [HarmonyPatch(typeof(Assets), nameof(Assets.ApplyPostLoadMods))]
    [HarmonyPriority(Priority.Low)]
    static class AfterRulesPatch
    {
        static void Postfix()
        {
            if (!Activation.IsModEnabled()) return;
            try
            {
                ContentRuntime.LoadAll();
                AddLootFields();
            }
            catch (Exception ex)
            {
                ContentRuntime.Problems.Add($"error: loading the mission content failed: {ex.Message}");
                Errors.Report("content", $"loading the mission content failed: {ex.Message}", ex);
            }
        }
    }
}
