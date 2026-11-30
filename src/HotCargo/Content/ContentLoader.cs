using System.Reflection;
using System.Text;

namespace HotCargo.Content;

/// <summary>
/// Spec 2612: runs the stories of a compiled content assembly. It binds each handle field to its ID, runs Define, and collects the
/// handles. No game state: the game and tools/content-check run the same code.
/// </summary>
internal static class ContentLoader
{
    internal sealed record Loaded(string Mod, IReadOnlyList<Story> Stories, IReadOnlyList<Handle> Handles, IReadOnlyList<string> Problems);

    /// <summary>The time that the Define methods of one mod may take (spec 2653).</summary>
    internal static readonly TimeSpan DefineBudget = TimeSpan.FromSeconds(5);

    /// <param name="mod">The mod ID, the first part of every full ID (spec 2655).</param>
    /// <param name="shortIds">True for Hot Cargo's own content: its full IDs use the short form in messages and saves keep the full form.</param>
    internal static Loaded Load(string mod, Assembly assembly)
    {
        var problems = new List<string>();
        var api = assembly.GetCustomAttribute<ContentApiAttribute>();
        if (api is null) problems.Add($"{mod}: the content has no [assembly: ContentApi({ContentApi.Major}, {ContentApi.Minor})]");
        else if (api.Major != ContentApi.Major) problems.Add($"{mod}: the content was written for API {api.Major}.{api.Minor}; this Hot Cargo has {ContentApi.Major}.{ContentApi.Minor}");
        if (problems.Count > 0) return new Loaded(mod, [], [], problems);

        var types = assembly.GetTypes().Where(t => typeof(Story).IsAssignableFrom(t) && !t.IsAbstract)
            .OrderBy(t => t.FullName, StringComparer.Ordinal).ToList();
        var stories = new List<Story>();
        var handles = new List<Handle>();
        foreach (var type in types)
        {
            if (!type.IsSealed) problems.Add($"{mod}: story {type.Name} must be sealed");
            if (type.GetConstructor(Type.EmptyTypes) is null)
            {
                problems.Add($"{mod}: story {type.Name} needs a constructor without parameters");
                continue;
            }
            var story = (Story)Activator.CreateInstance(type)!;
            stories.Add(story);
            string storyId = Snake(type.Name);
            // Instance fields hold the story's own handles; static fields hold handles that other stories name (shared spawns, pages).
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).OrderBy(f => f.MetadataToken))
            {
                if (!typeof(Handle).IsAssignableFrom(field.FieldType) || field.Name.Contains('<')) continue;
                if (field.GetValue(field.IsStatic ? null : story) is not Handle h)
                {
                    problems.Add($"{mod}: {type.Name}.{field.Name} holds no handle: write `= new()`");
                    continue;
                }
                if (h.Id is not null)
                {
                    problems.Add($"{mod}: {type.Name}.{field.Name} holds the handle {h.Name}, which another field holds already: each handle needs its own field");
                    continue;
                }
                h.Id = field.GetCustomAttribute<IdAttribute>()?.Id ?? $"{storyId}.{Snake(field.Name)}";
                h.FullId = $"{mod}/{h.Id}";
                handles.Add(h);
            }
        }

        foreach (var story in stories)
        {
            // The thread only enforces the time budget of Define (spec 2653); the result is used after the thread ends, in story order.
            var run = Task.Run(story.Define); // determinism: load code, not sim code; it waits for the thread.
            try
            {
                if (!run.Wait(DefineBudget)) problems.Add($"{mod}: {story.GetType().Name}.Define ran longer than {DefineBudget.TotalSeconds:0} s");
            }
            catch (AggregateException ex)
            {
                var inner = ex.InnerException ?? ex;
                problems.Add($"{mod}: {story.GetType().Name}.Define failed: {inner.GetType().Name}: {inner.Message}");
            }
        }
        return new Loaded(mod, stories, handles, problems);
    }

    /// <summary>"RumouredStash" to "rumoured_stash", "standingPage" to "standing_page".</summary>
    internal static string Snake(string name)
    {
        var sb = new StringBuilder(name.Length + 4);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsUpper(c))
            {
                if (i > 0 && name[i - 1] != '_') sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            else sb.Append(c == '_' && i == 0 ? "" : c.ToString());
        }
        return sb.ToString();
    }
}
