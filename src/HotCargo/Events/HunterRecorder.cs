using Cosmoteer.Localization;
using Cosmoteer.Ships.Parts;
using Cosmoteer.Simulation;
using HotCargo.Core;

namespace HotCargo.Events;

/// <summary>
/// Spec 2355: the Hunter Recorder from a hunter wreck (spec 2354). Its action "Read the search pattern" (handler "read_pattern") cuts heat
/// by Events.HunterRecorderHeatCut. Limit: the cut is free, so the paid-cut falloff of spec 2230 does not apply, and a recorder can wait in
/// the hold for the worst moment (user decision 2026-11-29). Revisit if a playtest shows that players hoard recorders.
/// </summary>
public static class HunterRecorder
{
    static float Cut(Run run) => run.T.Events.HunterRecorderHeatCut * run.T.Events.HeatScale;

    internal sealed class Handler : IItemActionHandler
    {
        public ItemActionResult Run(Run run, SimRoot sim, Part part, int playerIndex)
        {
            var ship = part.Ship ?? throw new InvalidOperationException("the recorder's part has no ship");
            float delta = run.AddHeat(-Cut(run), sim);
            Log.Info($"hunter recorder read on {ship.Metadata.PlainShipName}: heat {delta:+0.0;-0.0;0}");
            return new(Strings.FormatText("HotCargoItems/ReadPatternFmt", ship.Metadata.XmlShipName, delta.ToString("+0;-0;0")), Used: true);
        }

        public string? ToolTip(Run run, Part part) => Strings.FormatText("HotCargoItems/ReadPatternTipFmt", Cut(run).ToString("0.#"));
    }
}
