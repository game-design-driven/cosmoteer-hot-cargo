using Halfling.Serialization;
using HotCargo.Scaling;

namespace HotCargo.Core;

// Scaling's part of the shared RunState. An area adds its fields here, so it never edits Core files.

public sealed partial class RunState
{
    /// <summary>Spec 330: the new-game enemy scaling setting, the enemy multiplier with 2 players. Set once at run start.</summary>
    [Serialize(Optional = true)] public float EnemyScale = ScalingModel.DefaultSetting;
}
