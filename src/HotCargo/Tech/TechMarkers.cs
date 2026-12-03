using Cosmoteer;
using Cosmoteer.Localization;
using Cosmoteer.Resources;
using Cosmoteer.Ships;
using Cosmoteer.Simulation;
using Halfling.Graphics;
using HarmonyLib;
using HotCargo.Core;

namespace HotCargo.Tech;

/// <summary>
/// Spec 444: map markers for tech in the current system, with the vanilla object indicators (the blips of the zoomed-out map
/// and the off-screen arrows). Ship blips get a "TECH n" line: human ships with tech in vaults, and ships that other areas register.
/// Each tech crate (nugget) in space gets its own indicator with the Stolen Tech icon. GUI only: nothing here changes the sim.
/// </summary>
public static class TechMarkers
{
    static readonly List<Func<SimRoot, IEnumerable<(Ship Ship, int Units)>>> HolderSources = []; // static-state: boot-time tech holder provider registry

    /// <summary>
    /// Registers other ships that hold tech for the players, for example a friendly ship that keeps tech to return it later.
    /// The source runs each frame while a blip draws, so keep it cheap.
    /// </summary>
    public static void RegisterHolders(Func<SimRoot, IEnumerable<(Ship Ship, int Units)>> source) => HolderSources.Add(source);

    static bool On => Run.Current is { } run && run.T.Tech.TechMarkers;

    /// <summary>Tech units that the ship's blip shows: tech in the vaults of a human or derelict ship, plus the units of registered holders.</summary>
    public static int ShipUnits(Ship ship)
    {
        if (ship.Sim is not { } sim) return 0;
        int units = Vaults.HoldsForPlayers(sim, ship) ? Vaults.ShipTech(ship) : 0;
        foreach (var source in HolderSources)
            foreach (var (holder, n) in source(sim))
                if (holder == ship) units += n;
        return units;
    }

    [HarmonyPatch(typeof(ShipIndicatorSource), nameof(ShipIndicatorSource.GetNonMouseoverText))]
    static class ShipTag
    {
        static void Postfix(ShipIndicatorSource __instance, ref string? __result)
        {
            if (!On) return;
            // Spec 872: every ship blip runs this in every frame, so it has no closure. A failure logs once, like Errors.Guard.
            try
            {
                int units = ShipUnits(__instance.Ship);
                if (units <= 0) return;
                string key = __instance.Ship.IsHumanPlayerShip || __instance.Ship.IsJunk ? "HotCargoTech/MarkerTag" : "HotCargoTech/MarkerHeldTag";
                string tag = string.Format(Strings.GetText(key), units);
                // Spec 1550: tech in normal storage decays, and the blip says so.
                if (Vaults.HoldsForPlayers(__instance.Ship.Sim!, __instance.Ship) && Vaults.StorageTech(__instance.Ship) is > 0 and var decaying)
                    tag += " " + string.Format(Strings.GetText("HotCargoTech/MarkerDecayFmt"), decaying);
                __result = __result is null ? tag : tag + "\n" + __result;
            }
            catch (Exception ex) { Errors.Report("tech ship marker", ex.Message, ex); }
        }
    }

    /// <summary>Adds a crate indicator to each tech nugget that enters a sim, also nuggets that a save loads.</summary>
    [HarmonyPatch(typeof(SimNuggetManager), nameof(SimNuggetManager.AddNugget))]
    static class CrateAdded
    {
        static void Postfix(Nugget nugget) => Errors.Guard("tech crate marker", () =>
        {
            if (nugget.ResourceType != Vaults.TechId || nugget.Sim is not { } sim) return;
            // The indicator is a component of the nugget node, so it leaves the scene with the nugget.
            // Vanilla adds indicator components through the non-deterministic queue too (CrewSoul distance warnings).
            sim.EnqueueNonDeterministic(() => nugget.Components.Add(new CrateIndicator()));
        });
    }

    /// <summary>Derelicts that have an indicator or have one queued, so the tick adds each one once.</summary>
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Ship, DerelictIndicator> Derelicts = new();

    /// <summary>
    /// Spec 2125: sim tick. A derelict (junk) ship with the players' tech gets a marker, on screen and off screen: vanilla shows no
    /// indicator on a junk ship (ShipIndicatorSource.ShouldShowA), so its "TECH n" tag never drew. Adds a GUI component only.
    /// </summary>
    internal static void MarkDerelicts(Run run, SimRoot sim, double dt)
    {
        if (!run.T.Tech.TechMarkers) return;
        foreach (var ship in sim.Ships.AllShips)
        {
            if (!ship.IsJunk || Derelicts.TryGetValue(ship, out _) || Vaults.ShipTech(ship) == 0) continue;
            var indicator = new DerelictIndicator();
            Derelicts.Add(ship, indicator);
            // Vanilla adds indicator components through the non-deterministic queue too (CrewSoul distance warnings).
            sim.EnqueueNonDeterministic(() => ship.Components.Add(indicator));
        }
    }

    internal sealed class DerelictIndicator : ObjectIndicatorSource
    {
        int _units;

        public override Color Color => CrateIndicator.Gold;
        public override int Sort => 1;
        public override bool AllowInteractions => false;
        public override Halfling.Geometry.Vector2 WorldLocation => Node is Ship ship ? ship.WorldCenter : base.WorldLocation;
        public override float WorldRadius => Node is Ship ship ? ship.WorldBoundingRadius : 0f;

        public override bool? ShouldShowA(out bool allowOffScreen, out bool isPingable)
        {
            allowOffScreen = true;
            isPingable = false;
            // Every marker runs this in every frame, so it has no closure (spec 872). A failure logs once, like Errors.Guard.
            try
            {
                _units = On && Node is Ship { IsJunk: true } ship ? Vaults.ShipTech(ship) : 0;
                return _units > 0;
            }
            catch (Exception ex) { Errors.Report("tech derelict marker", ex.Message, ex); return false; }
        }

        public override void GetIcons(out ISprite normal, out ISprite highlighted, out ISprite pressed) => CrateIndicator.Icon(out normal, out highlighted, out pressed);

        public override string? GetNonMouseoverText() => string.Format(Strings.GetText("HotCargoTech/MarkerTag"), _units);
    }

    /// <summary>
    /// One marker for each group of crates: the crate with the lowest ID within ClusterRadius shows "TECH n", the others hide.
    /// Limit: the group is the crates near the leader, so two groups can share a crate at their edges. Revisit if counts look off.
    /// </summary>
    internal sealed class CrateIndicator : ObjectIndicatorSource
    {
        const float ClusterRadius = 100f;
        internal static readonly Color Gold = new(1f, 0.78f, 0.2f);
        readonly List<Nugget> _near = [];
        int _units;

        public override Color Color => Gold;
        public override int Sort => 1;
        public override bool AllowInteractions => false;

        public override bool? ShouldShowA(out bool allowOffScreen, out bool isPingable)
        {
            allowOffScreen = true;
            isPingable = false;
            if (!On || Node is not Nugget self || self.Sim is not { } sim) return false;
            _near.Clear();
            sim.Nuggets.FindIntersectingWith(new Halfling.Geometry.Circle(self.WorldLocation, ClusterRadius), _near, n => n.ResourceType == Vaults.TechId);
            // Loops, not LINQ: this runs for each crate in every frame (spec 872).
            int units = 0;
            foreach (var n in _near)
            {
                if (n.UniqueID.CompareTo(self.UniqueID) < 0) return false;
                units += n.Quantity;
            }
            _units = Math.Max(1, units);
            return true;
        }

        /// <summary>Tech units in the group this marker leads, as of the last frame. For autotests.</summary>
        internal int Units => _units;

        public override void GetIcons(out ISprite normal, out ISprite highlighted, out ISprite pressed) => Icon(out normal, out highlighted, out pressed);

        internal static void Icon(out ISprite normal, out ISprite highlighted, out ISprite pressed)
        {
            ISprite icon = GameApp.Rules.GetResourceRules(Vaults.TechId).Icon ?? throw new InvalidOperationException($"{Vaults.TechId} has no icon");
            normal = highlighted = pressed = icon;
        }

        public override string? GetNonMouseoverText() =>
            _units > 1 ? string.Format(Strings.GetText("HotCargoTech/MarkerTag"), _units) : Strings.GetText("HotCargoTech/MarkerCrate");
    }
}
