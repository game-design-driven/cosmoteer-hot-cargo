using Halfling.Serialization;
using HotCargo.Stash;

namespace HotCargo.Core;

// Stash's part of the shared Tunables. The Rumoured Stash is content (mod/content/RumouredStash.cs, spec 77); its numbers stay here.

public sealed partial class Tunables
{
    [Serialize(Optional = true)] public StashTunables Stash = new();
}
