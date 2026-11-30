using System.Reflection;
using System.Runtime.Loader;
using HotCargo.Content;

// Spec 2654: content-check <content folder> [--mod <mod ID>] [--ids <GameIds.g.cs>] [--expect-error <text>]
// Compiles the folder with the game's compiler and content rules, runs its stories and the content checks, and prints each problem.
// Exit 0 when there is no error (warnings print but pass until batch 11 of spec 2697), 1 on errors, 2 on bad arguments.
static string Meta(string key) => typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == key).Value!;

string? folder = null, mod = "yarden_zamir.hot_cargo", expect = null;
string ids = Path.Combine(AppContext.BaseDirectory, "GameIds.g.cs");
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--mod": mod = args[++i]; break;
        case "--ids": ids = args[++i]; break;
        case "--expect-error": expect = args[++i]; break;
        default: folder = args[i]; break;
    }
}
if (folder is null || !Directory.Exists(folder))
{
    Console.Error.WriteLine("usage: content-check <content folder> [--mod <mod ID>] [--ids <GameIds.g.cs>] [--expect-error <text>]");
    return 2;
}

string gameBin = Meta("CosmoteerBin"), hotCargoBin = Meta("HotCargoBin");
AssemblyLoadContext.Default.Resolving += (ctx, name) =>
{
    string path = Path.Combine(hotCargoBin, name.Name + ".dll");
    return File.Exists(path) ? ctx.LoadFromAssemblyPath(path) : null;
};
// The game ships win-x64 ReadyToRun images; outside Windows they load as IL-only copies (tools/headless-sim/GameAssemblies.cs).
if (OperatingSystem.IsWindows())
    AssemblyLoadContext.Default.Resolving += (ctx, name) =>
        File.Exists(Path.Combine(gameBin, name.Name + ".dll")) ? ctx.LoadFromAssemblyPath(Path.Combine(gameBin, name.Name + ".dll")) : null;
else GameAssemblies.Install();
return Check.Run(folder, mod, ids, expect, hotCargoBin, gameBin);

static class Check
{
    internal static int Run(string folder, string mod, string idsFile, string? expect, string hotCargoBin, string gameBin)
    {
        var files = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(p => new ContentCompiler.Source(Path.GetRelativePath(folder, p), File.ReadAllText(p))).ToList();
        string gameIds = File.ReadAllText(idsFile);
        var refs = ContentCompiler.References([Path.Combine(hotCargoBin, "HotCargo.dll"), Path.Combine(gameBin, "Cosmoteer.dll"), Path.Combine(gameBin, "HalflingCore.dll")]);
        var result = ContentCompiler.Compile($"HotCargoContent.check", files, gameIds, refs, Guid.Empty);
        var lines = result.Problems.Select(p => $"error {p.File}:{p.Line}: {p.Message}").ToList();
        if (result.Image is not null)
        {
            var loaded = ContentLoader.Load(mod, Assembly.Load(result.Image));
            lines.AddRange(loaded.Problems.Select(p => $"error {p}"));
            lines.AddRange(ContentChecks.Check(loaded.Handles).Select(p => p.Line));
            Console.WriteLine($"content-check: {files.Count} files, {loaded.Stories.Count} stories, {loaded.Handles.Count} handles");
        }
        foreach (string line in lines) Console.WriteLine(line);
        int errors = lines.Count(l => l.StartsWith("error", StringComparison.Ordinal));
        if (expect is not null)
        {
            bool found = lines.Any(l => l.Contains(expect, StringComparison.Ordinal));
            Console.WriteLine(found ? $"content-check: the expected error is there: {expect}" : $"content-check: MISSING the expected error: {expect}");
            return found ? 0 : 1;
        }
        Console.WriteLine($"content-check: {errors} errors, {lines.Count - errors} warnings");
        return errors > 0 ? 1 : 0;
    }
}

/// <summary>The log sink that the linked GameAssemblies.cs writes to (the headless sim has its own).</summary>
static class Out
{
    public static void Line(string text) => Console.Error.WriteLine(text);
}
