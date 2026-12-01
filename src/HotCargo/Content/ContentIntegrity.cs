using System.Reflection;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer;
using Halfling;
using Halfling.Serialization;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2672: the integrity hash of a content objective: each member with [Serialize] that its own type declares (the base Objective
/// hashes its own), in declaration order, through RunHash. So a new saved field is in the co-op check without a second list.
/// </summary>
internal static class ContentIntegrity
{
    static readonly Dictionary<Type, MemberInfo[]> Members = [];

    internal static void Add(IntegrityHash iHash, object value)
    {
        foreach (var m in SavedMembers(value.GetType()))
            RunHash.Of(m switch
            {
                FieldInfo f => f.GetValue(value),
                PropertyInfo p => p.GetValue(value),
                _ => throw new InvalidOperationException($"integrity: {m.Name} is no field or property"),
            }).GetIntegrityHash(iHash);
    }

    static MemberInfo[] SavedMembers(Type type)
    {
        lock (Members)
        {
            if (Members.TryGetValue(type, out var known)) return known;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            return Members[type] = type.GetFields(flags).Cast<MemberInfo>().Concat(type.GetProperties(flags))
                .Where(m => m.IsDefined(typeof(SerializeAttribute), inherit: false)).OrderBy(m => m.MetadataToken).ToArray();
        }
    }
}
