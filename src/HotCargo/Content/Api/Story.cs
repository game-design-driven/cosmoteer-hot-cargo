using System.Runtime.CompilerServices;
using HotCargo.Core;

namespace HotCargo.Content;

/// <summary>
/// Spec 2612: a story. A content file declares one or more sealed subclasses. A story declares its handles as fields and gives them
/// their content in <see cref="Define"/>. The loader runs Define once at load, on every machine.
/// </summary>
public abstract class Story
{
    /// <summary>Gives every handle field of this story its content.</summary>
    public abstract void Define();
}

/// <summary>Spec 2612: pins the ID of a handle field, instead of the field name in snake case.</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class IdAttribute(string id) : Attribute
{
    public string Id { get; } = id;
}

/// <summary>Spec 2656: the API version that a content assembly was written for. The loader refuses another major version.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class ContentApiAttribute(int major, int minor) : Attribute
{
    public int Major { get; } = major;
    public int Minor { get; } = minor;
}

/// <summary>Spec 2656: the version of this API.</summary>
public static class ContentApi
{
    public const int Major = 1;
    public const int Minor = 0;
}

/// <summary>
/// A named piece of content (spec 2612). The loader gives each handle field its ID: the story and the field in snake case, or the
/// <see cref="IdAttribute"/>. Content refers to other content only through handles, so the compiler checks every reference.
/// </summary>
public abstract class Handle
{
    /// <summary>The short ID, "story.field". Null until the loader binds the handle.</summary>
    internal string? Id { get; set; }
    /// <summary>The full ID, "mod/story.field" (spec 2655).</summary>
    internal string? FullId { get; set; }
    /// <summary>How often content defined this handle. The check wants exactly one (spec 2661).</summary>
    internal int Definitions { get; private protected set; }
    /// <summary>The kind for messages: "mission", "spawn", and so on.</summary>
    internal abstract string Kind { get; }
    /// <summary>False for a handle that is only a name (a flag, a page result): it needs no Is(...).</summary>
    internal virtual bool NeedsDefinition => true;

    /// <summary>The full ID, else a note that the handle is not bound yet. For log lines.</summary>
    internal string Name => FullId ?? Id ?? $"(unbound {Kind})";

    /// <summary>A handle that the API defines itself (for example <see cref="Steps.CollectPay"/>). It needs no Define.</summary>
    internal bool BuiltIn { get; init; }
}

/// <summary>A handle whose content is one definition object.</summary>
public abstract class Handle<TDefinition> : Handle where TDefinition : class
{
    internal TDefinition? Definition { get; private set; }

    /// <summary>Gives the handle its content. Call it once, in <see cref="Story.Define"/>.</summary>
    public void Is(TDefinition definition)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        Definitions++;
    }

    /// <summary>The definition, or a loud error naming the handle when content never defined it.</summary>
    internal TDefinition Required => Definition ?? throw new InvalidOperationException($"{Kind} {Name} has no definition");
}

/// <summary>
/// Spec 2616: a number that content reads from the live tunables when the runtime needs it. Write an expression lambda:
/// <c>t =&gt; t.Stash.OfferChance</c>. For a constant, write <c>_ =&gt; 0.5f</c>.
/// </summary>
public delegate T Tuned<out T>(Tunables t);
