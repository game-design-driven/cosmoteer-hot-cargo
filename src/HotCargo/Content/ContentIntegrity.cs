using System.Reflection;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer;
using Halfling;
using Halfling.Serialization;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2672: the integrity hash of content state: each member with [Serialize] that the type and its base types in this assembly declare
/// (a vanilla base type, like Objective, hashes its own), base first, in declaration order. So a new saved field is in the co-op check
/// without a second list. A member that holds a state object of this assembly (a step's or a role's runtime, the guard state) hashes its
/// kind and its members, also when it has no member; any other value goes through RunHash.
/// </summary>
internal static class ContentIntegrity
{
    static readonly Dictionary<Type, MemberInfo[]> Members = []; // static-state: process-lifetime reflection cache keyed by Type
    static readonly Assembly Own = typeof(ContentIntegrity).Assembly;

    internal static void Add(IntegrityHash iHash, object value)
    {
        foreach (var m in SavedMembers(value.GetType()))
        {
            object? v = m switch
            {
                FieldInfo f => f.GetValue(value),
                PropertyInfo p => p.GetValue(value),
                _ => throw new InvalidOperationException($"integrity: {m.Name} is no field or property"),
            };
            if (v is not null && v.GetType() is { IsClass: true } type && type.Assembly == Own)
            {
                ((int)ContentRuntimeModel.StableHash(type.Name)).GetIntegrityHash(iHash);
                Add(iHash, v);
            }
            else RunHash.Of(v).GetIntegrityHash(iHash);
        }
    }

    static MemberInfo[] SavedMembers(Type type)
    {
        lock (Members)
        {
            if (Members.TryGetValue(type, out var known)) return known;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var chain = new List<Type>();
            for (Type? t = type; t is not null && t.Assembly == Own; t = t.BaseType) chain.Insert(0, t);
            return Members[type] = chain.SelectMany(t => t.GetFields(flags).Cast<MemberInfo>().Concat(t.GetProperties(flags))
                .Where(m => m.IsDefined(typeof(SerializeAttribute), inherit: false)).OrderBy(m => m.MetadataToken)).ToArray();
        }
    }
}
