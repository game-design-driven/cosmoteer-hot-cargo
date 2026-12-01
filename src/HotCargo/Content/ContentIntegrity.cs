using System.Collections;
using System.Reflection;
using Cosmoteer;
using Halfling;
using Cosmoteer.Game;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Halfling.Geometry;
using Halfling.PortableHashing;
using Halfling.Serialization;

namespace HotCargo.Content;

/// <summary>
/// Spec 2672: the integrity hash of a content objective from every value that it saves: the members with [Serialize] that its own type
/// declares (the base Objective hashes its own), in declaration order, nested saved classes and lists included. So a new saved field
/// is in the co-op check without a second list to keep. A value of a type that this hash does not know fails loudly.
/// </summary>
internal static class ContentIntegrity
{
    static readonly Dictionary<Type, MemberInfo[]> Members = [];

    internal static void Add(IntegrityHash iHash, object value)
    {
        foreach (var m in SavedMembers(value.GetType()))
            Value(iHash, m switch
            {
                FieldInfo f => f.GetValue(value),
                PropertyInfo p => p.GetValue(value),
                _ => throw new InvalidOperationException($"integrity: {m.Name} is no field or property"),
            }, $"{value.GetType().Name}.{m.Name}");
    }

    static MemberInfo[] SavedMembers(Type type)
    {
        lock (Members)
        {
            if (Members.TryGetValue(type, out var known)) return known;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var saved = type.GetFields(flags).Cast<MemberInfo>().Concat(type.GetProperties(flags))
                .Where(m => m.IsDefined(typeof(SerializeAttribute), inherit: false))
                .OrderBy(m => m.MetadataToken).ToArray();
            return Members[type] = saved;
        }
    }

    static void Value(IntegrityHash iHash, object? v, string where)
    {
        switch (v)
        {
            case null: (-1).GetIntegrityHash(iHash); break;
            case string s: ContentRuntimeModel.StableHash(s).GetIntegrityHash(iHash); break;
            case int i: i.GetIntegrityHash(iHash); break;
            case ulong u: u.GetIntegrityHash(iHash); break;
            case bool b: (b ? 1 : 0).GetIntegrityHash(iHash); break;
            case double d: BitConverter.DoubleToInt64Bits(d).GetIntegrityHash(iHash); break;
            case float f: BitConverter.SingleToInt32Bits(f).GetIntegrityHash(iHash); break;
            case Vector2 p:
                BitConverter.SingleToInt32Bits(p.X).GetIntegrityHash(iHash);
                BitConverter.SingleToInt32Bits(p.Y).GetIntegrityHash(iHash);
                break;
            case ObjectID id: ContentRuntimeModel.StableHash(id.ToString()).GetIntegrityHash(iHash); break;
            case ObjectiveTargetShip ship: ship.GetIntegrityHash(iHash); break;
            case IList list:
                list.Count.GetIntegrityHash(iHash);
                foreach (var item in list) Value(iHash, item, where);
                break;
            case var saved when saved.GetType().IsDefined(typeof(ReflectiveSerializationAttribute), inherit: false): Add(iHash, saved); break;
            default: throw new InvalidOperationException($"integrity: {where} has the type {v.GetType().Name}, which the content integrity hash does not know");
        }
    }
}
