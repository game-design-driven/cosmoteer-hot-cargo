using Cosmoteer.Data;
using Cosmoteer.Factions;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career.Missions.Rewards;
using Halfling;
using Halfling.Geometry;
using Halfling.PortableHashing;
using Halfling.Random;
using Halfling.Serialization;
using VanillaMission = Cosmoteer.Modes.Career.Missions.Mission;

namespace HotCargo.Content;

/// <summary>
/// Spec 2627: rules type "HotCargoContentPay", one entry of a content mission's <see cref="MissionDef.Pay"/>. The binding writes it; the
/// tunable factor is read when the offer spawns, so a tunables change applies to the next offer.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoContentPay")]
[TrackMultipleReferences]
[ReflectivePortableHashing(Explicit = true)]
internal sealed class ContentPayReward : RewardSpawner
{
    /// <summary>The full content ID of the mission.</summary>
    [Serialize, PortableHash] public string Content = "";
    [Serialize, PortableHash] public int Index;

    public override Reward? CreateReward(VanillaMission mission, Rand rand, SpawnedObjectCollection objects, Vector2 loc, Range<int>? tierRange, ID<FactionRules>? faction)
    {
        var pay = ContentRuntime.Plan(Content).Definition.Pay;
        if (Index < 0 || Index >= pay.Count) throw new InvalidOperationException($"{Content}: no pay {Index}; the mission has {pay.Count}");
        return ContentRuntime.CreateReward(pay[Index], mission, rand, objects, loc, tierRange, ContentRuntime.TunablesFor(mission.Game), faction);
    }
}
