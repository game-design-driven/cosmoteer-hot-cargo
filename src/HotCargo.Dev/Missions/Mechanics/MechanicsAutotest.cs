using Cosmoteer.Ships.Parts;
using HotCargo.Dev;

namespace HotCargo.Missions.Mechanics;

/// <summary>Autotest commands and fields of the Mechanics area. Test only. The content missions use the generic ms_* commands (spec 2668).</summary>
internal static class MechanicsAutotest
{
    internal static void Register()
    {
        // mech_set <MechanicsTunables field> <value>: changes a live tunable for this run (spawn chances apply from the next system); a
        // field of a nested section is "Section.Field" (mech_set ClaimJumpers.OreGoal 12). Test only.
        Autotest.Commands["mech_set"] = arg => Autotest.SetField(Autotest.RequireRun().T.Mechanics, arg);

        // Spec 1973. mission_parts: parts with the tag hc_mission_only; mission_parts_buildable: those of them that the build menu offers
        // (vanilla IsBuildable). part_buildable_set <part ID> on|off and part_check: break the rule on purpose, then run the check again
        // (test only; it changes shared rules objects).
        static IEnumerable<PartRules> MissionParts() => Cosmoteer.GameApp.Rules.Ships.SelectMany(s => s.Parts).DistinctBy(p => p.ID)
            .Where(p => p.TypeCategories?.Contains(new Cosmoteer.Data.ID<PartCategory>("hc_mission_only")) == true);
        Autotest.Fields["mission_parts"] = () => MissionParts().Count();
        Autotest.Fields["mission_parts_buildable"] = () => MissionParts().Count(p => p.IsBuildable);
        Autotest.Commands["part_buildable_set"] = arg =>
        {
            var p = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in Cosmoteer.GameApp.Rules.Ships.SelectMany(s => s.Parts).Where(r => r.ID.ToString() == p[0])) part.IsBuildable = p[1] == "on";
        };
        Autotest.Commands["part_check"] = _ => Invariants.MissionPartsNotBuildable(force: true);
    }
}
