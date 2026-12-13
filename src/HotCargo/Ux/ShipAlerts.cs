using Cosmoteer;
using Cosmoteer.Game;
using Cosmoteer.Gui;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Halfling;
using HotCargo.Ui;

namespace HotCargo.Ux;

/// <summary>
/// V2. Vanilla removes the icon of a lost ship without a word, and shows "no control" only for one selected ship.
/// This shows a red banner, plays the error sound and logs a chat line when one of your ships is destroyed,
/// becomes derelict, or loses control. GUI only.
/// </summary>
static class ShipAlerts
{
    enum Kind { Destroyed, Derelict, NoControl }

    /// <summary>Local ships of the last poll and whether they could execute commands. Cleared when the sim changes.</summary>
    static readonly Dictionary<Ship, bool> Tracked = []; // static-state: cleared when the sim changes
    static readonly HashSet<Ship> Seen = []; // static-state: scratch space cleared on each poll
    static SimRoot? _polledSim;
    static double _nextPoll;

    internal static void OnFrame()
    {
        var game = App.Director.States.OfType<GameRoot>().FirstOrDefault();
        if (game?.Sim is not { } sim) return;
        bool on = UxKit.On(s => s.ShipLossAlerts);
        double now = App.Clock.Time.Seconds;
        if (now < _nextPoll) return;
        _nextPoll = now + 0.25;
        // A system jump or a load replaces the sim. Start again without alerts, so a jump does not read as a loss.
        bool fresh = sim != _polledSim;
        if (fresh) { Tracked.Clear(); _polledSim = sim; }
        Seen.Clear();
        foreach (var ship in sim.Ships.LocalPlayerShips)
        {
            bool can = ship.Commands.CanExecuteCommands;
            if (Tracked.TryGetValue(ship, out bool could) && could && !can && on)
                Show(game, Kind.NoControl, ship.Metadata.PlainShipName, ship);
            Tracked[ship] = can;
            Seen.Add(ship);
        }
        // A ship that left the local list in the same sim was destroyed (disposed or no parts left) or became derelict (junk).
        // A local jump keeps the parts and the owner, and a transfer to another player keeps the parts, so neither alerts.
        foreach (var ship in Tracked.Keys.Where(s => !Seen.Contains(s)).ToList())
        {
            Tracked.Remove(ship);
            if (!on || Weld.WeldArea.Welded.Contains(ship.UniqueID)) continue;
            if (ship.IsDisposed || ship.Parts.Count == 0) Show(game, Kind.Destroyed, ship.Metadata.PlainShipName, null);
            else if (ship.IsJunk) Show(game, Kind.Derelict, ship.Metadata.PlainShipName, null);
        }
    }

    /// <summary>Alerts shown since start. For autotests.</summary>
    internal static int Shown;
    internal static int TrackedCount => Tracked.Count;

    static void Show(GameRoot game, Kind kind, string name, Ship? ship)
    {
        Shown++;
        Log.Info($"ux: ship alert {kind} {name}");
        string text = kind switch
        {
            Kind.Destroyed => UxKit.Format("ShipLostFmt", name),
            Kind.Derelict => UxKit.Format("ShipDerelictFmt", name),
            _ => UxKit.Format("ShipNoControlFmt", name, ship?.Commands.CommandPointsUsed ?? 0, ship?.Commands.CommandPointsProvided ?? 0),
        };
        UxKit.ChatLine(game, $"<bad>{Halfling.StringTools.EscapeForXml(text)}</bad>");
        game.Gui.PlayErrorSound();
        UxKit.Banner(game, text, WidgetRules.Instance.BadTextColor);
    }
}
