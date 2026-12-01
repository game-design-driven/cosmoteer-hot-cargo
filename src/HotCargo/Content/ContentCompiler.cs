using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace HotCargo.Content;

/// <summary>
/// Spec 2653: compiles the content files of one mod into an assembly image, then checks every symbol that the content uses
/// (<see cref="ContentSymbols"/>). It reads no game state: the caller passes the game IDs.
/// </summary>
internal static class ContentCompiler
{
    internal sealed record Source(string Path, string Text);

    internal sealed record Problem(string File, int Line, string Message);

    /// <summary>Image is null when Problems is not empty.</summary>
    internal sealed record Result(byte[]? Image, IReadOnlyList<Problem> Problems, string Hash);

    /// <summary>
    /// The cache key: the content files, the generated game IDs and the API assembly. A change in any of them compiles again
    /// (spec 2653). Files go in by path order, so the order on disk does not matter.
    /// </summary>
    internal static string Hash(IReadOnlyList<Source> files, string gameIds, Guid apiVersion)
    {
        using var sha = SHA256.Create();
        void Add(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s);
            sha.TransformBlock(BitConverter.GetBytes(b.Length), 0, 4, null, 0);
            sha.TransformBlock(b, 0, b.Length, null, 0);
        }
        Add(apiVersion.ToString());
        Add(gameIds);
        foreach (var f in files.OrderBy(f => f.Path, StringComparer.Ordinal))
        {
            Add(f.Path);
            Add(f.Text);
        }
        sha.TransformFinalBlock([], 0, 0);
        return Convert.ToHexString(sha.Hash!)[..16];
    }

    /// <param name="assemblyName">A unique name for the mod's content assembly.</param>
    /// <param name="files">The content files, with paths relative to the mod's content folder.</param>
    /// <param name="gameIds">The generated game ID source (spec 2613).</param>
    /// <param name="references">Metadata references: the system assemblies, HotCargo.dll and the game assemblies that its API names.</param>
    internal static Result Compile(string assemblyName, IReadOnlyList<Source> files, string gameIds, IReadOnlyList<MetadataReference> references, Guid apiVersion)
    {
        string hash = Hash(files, gameIds, apiVersion);
        var parse = new CSharpParseOptions(LanguageVersion.Latest);
        // The generated tree is the one that the content rules skip: by instance, so a content file with the same name is still checked.
        var idsTree = CSharpSyntaxTree.ParseText(gameIds, parse, GameIdsPath, Encoding.UTF8);
        var trees = files.Select(f => CSharpSyntaxTree.ParseText(f.Text, parse, f.Path, Encoding.UTF8)).Append(idsTree).ToList();
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable,
            allowUnsafe: false,
            deterministic: true,
            optimizationLevel: OptimizationLevel.Release,
            generalDiagnosticOption: ReportDiagnostic.Default);
        var compilation = CSharpCompilation.Create(assemblyName, trees, references, options);

        var problems = new List<Problem>();
        foreach (var d in compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).OrderBy(d => d.Location.SourceTree?.FilePath, StringComparer.Ordinal).ThenBy(d => d.Location.SourceSpan.Start))
            problems.Add(At(d.Location, $"{d.Id}: {d.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"));
        if (problems.Count > 0) return new Result(null, problems, hash);

        foreach (var tree in trees)
        {
            if (ReferenceEquals(tree, idsTree)) continue;
            var model = compilation.GetSemanticModel(tree);
            problems.AddRange(ContentSymbols.Check(tree, model).Select(p => At(p.Location, p.Message)));
        }
        if (problems.Count > 0) return new Result(null, problems, hash);

        using var image = new MemoryStream();
        var emit = compilation.Emit(image);
        if (!emit.Success)
            return new Result(null, [.. emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => At(d.Location, d.GetMessage(System.Globalization.CultureInfo.InvariantCulture)))], hash);
        return new Result(image.ToArray(), [], hash);
    }

    /// <summary>The path that problems in the generated game IDs name.</summary>
    internal const string GameIdsPath = "GameIds.g.cs";

    static Problem At(Location location, string message)
    {
        var span = location.GetLineSpan();
        return new Problem(span.Path.Length > 0 ? span.Path : "?", span.StartLinePosition.Line + 1, message);
    }

    /// <summary>
    /// Metadata references for a content compile: the core system assemblies of the running .NET and the given assembly files
    /// (HotCargo.dll, and the game assemblies that the API names in its signatures).
    /// </summary>
    internal static List<MetadataReference> References(IEnumerable<string> extraFiles)
    {
        string[] system = ["System.Private.CoreLib.dll", "System.Runtime.dll", "System.Collections.dll", "System.Linq.dll", "netstandard.dll", "System.Runtime.Extensions.dll"];
        var platform = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator)
            .Where(p => system.Contains(Path.GetFileName(p), StringComparer.OrdinalIgnoreCase));
        return [.. platform.Concat(extraFiles).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).Select(p => MetadataReference.CreateFromFile(p))];
    }
}

/// <summary>
/// Spec 2653: the symbols that content may use. Content may use the content API (namespace HotCargo.Content), read the fields of the
/// tunables, and use a short list of system types. Everything else is refused, so content cannot read the clock, a random source,
/// files, threads or the game, and every machine runs the same content the same way. Limit: a determinism rule, not a sandbox.
/// </summary>
internal static class ContentSymbols
{
    internal sealed record Refusal(Location Location, string Message);

    /// <summary>System types that content may use. Members of a listed type are allowed unless <see cref="RefusedMembers"/> names them.</summary>
    static readonly HashSet<string> AllowedTypes = new(StringComparer.Ordinal)
    {
        "System.Object", "System.String", "System.Boolean", "System.Char", "System.Byte", "System.Int16", "System.Int32", "System.Int64",
        "System.UInt16", "System.UInt32", "System.UInt64", "System.Single", "System.Double", "System.Decimal", "System.Void",
        "System.Math", "System.MathF", "System.Range", "System.Index", "System.Nullable`1", "System.Array",
        "System.Func`1", "System.Func`2", "System.Func`3", "System.Func`4", "System.Action", "System.Action`1", "System.Action`2",
        "System.ValueTuple`2", "System.ValueTuple`3", "System.ValueTuple`4",
        "System.Collections.Generic.List`1", "System.Collections.Generic.IEnumerable`1", "System.Collections.Generic.IReadOnlyList`1",
        "System.Collections.Generic.IList`1", "System.Collections.Generic.ICollection`1", "System.Collections.Generic.IReadOnlyCollection`1",
        "System.Collections.Generic.IEnumerator`1", "System.Collections.Generic.KeyValuePair`2",
        "System.Linq.Enumerable",
        "System.Exception", "System.InvalidOperationException", "System.ArgumentException", "System.ArgumentOutOfRangeException",
        "System.Runtime.CompilerServices.CompilerGeneratedAttribute", "System.Runtime.CompilerServices.NullableAttribute",
        "System.Runtime.CompilerServices.NullableContextAttribute", "System.Runtime.CompilerServices.RefSafetyRulesAttribute",
        "System.Runtime.CompilerServices.IsExternalInit", "System.Runtime.CompilerServices.RequiredMemberAttribute",
        "System.Runtime.CompilerServices.SetsRequiredMembersAttribute", "System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute",
        "System.Runtime.CompilerServices.RuntimeHelpers", "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute",
    };

    /// <summary>Members of allowed types that still change from machine to machine or read machine state.</summary>
    static readonly HashSet<string> RefusedMembers = new(StringComparer.Ordinal)
    {
        // Hash codes of strings are random per process.
        "GetHashCode",
        // Reflection.
        "GetType",
        // Number and date formatting follow the culture of the machine: Text builds display strings (spec 2616).
        "ToString", "Format", "Parse", "TryParse",
    };

    static bool IsGameId(ITypeSymbol type) => type.AllInterfaces.Any(i => i.Name == nameof(IGameId));

    internal static List<Refusal> Check(SyntaxTree tree, SemanticModel model)
    {
        var refusals = new List<Refusal>();
        var seen = new HashSet<(int, string)>();
        void Refuse(SyntaxNode node, string message)
        {
            if (seen.Add((node.SpanStart, message))) refusals.Add(new Refusal(node.GetLocation(), message));
        }

        foreach (var node in tree.GetRoot().DescendantNodes())
        {
            switch (node)
            {
                case IdentifierNameSyntax { Identifier.Text: "dynamic" } when model.GetTypeInfo(node).Type is { TypeKind: TypeKind.Dynamic }:
                    Refuse(node, "dynamic is not allowed in content");
                    continue;
                case InterpolatedStringExpressionSyntax when model.GetTypeInfo(node).ConvertedType is { } t && t.SpecialType == SpecialType.System_String:
                    Refuse(node, "an interpolated string builds a plain string: use Text (spec 2616), so numbers do not follow the machine's culture");
                    continue;
                case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression } add
                    when model.GetTypeInfo(add).Type?.SpecialType == SpecialType.System_String
                         && new[] { add.Left, add.Right }.Any(side => model.GetTypeInfo(side).Type is { SpecialType: not SpecialType.System_String and not SpecialType.System_Char }):
                    Refuse(node, "adding a value to a string formats it in the machine's culture: use Text (spec 2616)");
                    continue;
                // new, with, default(T) and the default literal; an array of IDs that new T[n] fills with defaults.
                case BaseObjectCreationExpressionSyntax or WithExpressionSyntax or DefaultExpressionSyntax or LiteralExpressionSyntax { RawKind: (int)SyntaxKind.DefaultLiteralExpression }
                    when model.GetTypeInfo(node).ConvertedType is { } idType && IsGameId(idType):
                    Refuse(node, $"a {idType.Name} comes from the class Game, so the loaded rules check it (spec 2615); content does not make one");
                    continue;
                case ArrayCreationExpressionSyntax { Initializer: null } when model.GetTypeInfo(node).Type is IArrayTypeSymbol { ElementType: var element } && IsGameId(element):
                    Refuse(node, $"new {element.Name}[n] fills the array with empty IDs; use a list of Game IDs (spec 2615)");
                    continue;
                case AssignmentExpressionSyntax assign when model.GetSymbolInfo(assign.Left).Symbol is IFieldSymbol f && IsTunables(f.ContainingType):
                    Refuse(node, $"content only reads tunables: {f.ContainingType.Name}.{f.Name} is written here");
                    continue;
            }

            var symbol = model.GetSymbolInfo(node).Symbol;
            if (symbol is not null && Why(symbol) is { } why) Refuse(node, why);
            var type = model.GetTypeInfo(node).Type;
            if (type is not null && Why(type) is { } whyType) Refuse(node, whyType);
        }
        return refusals;
    }

    /// <summary>Null when content may use the symbol; else the reason.</summary>
    static string? Why(ISymbol symbol)
    {
        switch (symbol)
        {
            case ILocalSymbol or IParameterSymbol or ILabelSymbol or IRangeVariableSymbol or IDiscardSymbol or IPreprocessingSymbol:
                return null;
            case INamespaceSymbol:
                return null;
            case ITypeParameterSymbol:
                return null;
            case IArrayTypeSymbol array:
                return Why(array.ElementType);
            case IPointerTypeSymbol or IFunctionPointerTypeSymbol:
                return "pointers are not allowed in content";
            case IDynamicTypeSymbol:
                return "dynamic is not allowed in content";
        }

        if (symbol is INamedTypeSymbol named)
        {
            if (named.IsTupleType) return named.TupleElements.Select(e => Why(e.Type)).FirstOrDefault(w => w is not null);
            if (named.IsGenericType && !SymbolEqualityComparer.Default.Equals(named, named.OriginalDefinition))
                return Why(named.OriginalDefinition) ?? named.TypeArguments.Select(Why).FirstOrDefault(w => w is not null);
            return TypeAllowed(named) ? null : $"content may not use {named.ToDisplayString()}";
        }

        var container = symbol.ContainingType;
        if (container is null) return null;
        if (symbol is IMethodSymbol { ReducedFrom: { } reduced }) return Why(reduced);
        if (!TypeAllowed(container.OriginalDefinition)) return $"content may not use {symbol.ToDisplayString()}";
        if (IsContent(container) || IsApi(container)) return null;
        if (IsTunables(container)) return symbol is IFieldSymbol or IPropertySymbol ? null : $"content only reads tunables, not {symbol.Name}";
        return RefusedMembers.Contains(symbol.Name) ? $"content may not use {symbol.ToDisplayString()}" : null;
    }

    /// <summary>Public enums of HotCargo.dll: page triggers, hail targets, memory kinds. They hold no behavior, and the API names them.</summary>
    static bool IsHotCargoEnum(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Enum && type.ContainingAssembly?.Name == "HotCargo" && type.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public;

    static bool TypeAllowed(INamedTypeSymbol type) =>
        IsContent(type) || IsApi(type) || IsTunables(type) || IsHotCargoEnum(type) || AllowedTypes.Contains(MetadataName(type));

    /// <summary>Types that the content declares itself (in source).</summary>
    static bool IsContent(INamedTypeSymbol type) => type.Locations.Any(l => l.IsInSource);

    /// <summary>The content API: namespace HotCargo.Content and below, public types only.</summary>
    static bool IsApi(INamedTypeSymbol type) =>
        type.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public && Namespace(type) is { } ns && (ns == "HotCargo.Content" || ns.StartsWith("HotCargo.Content.", StringComparison.Ordinal));

    /// <summary>The tunables: HotCargo.Tunables and every type that one of its fields reaches (sections, rows, enums).</summary>
    static bool IsTunables(INamedTypeSymbol type)
    {
        var assembly = type.ContainingAssembly;
        if (assembly?.Name != "HotCargo") return false;
        if (!TunablesTypes.TryGetValue(assembly, out var set))
        {
            set = Reach(assembly);
            TunablesTypes[assembly] = set;
        }
        return set.Contains(type.OriginalDefinition);
    }

    static readonly Dictionary<IAssemblySymbol, HashSet<INamedTypeSymbol>> TunablesTypes = new(SymbolEqualityComparer.Default);

    static HashSet<INamedTypeSymbol> Reach(IAssemblySymbol assembly)
    {
        var set = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var root = assembly.GetTypeByMetadataName("HotCargo.Core.Tunables");
        var todo = new Stack<INamedTypeSymbol>();
        if (root is not null) todo.Push(root);
        while (todo.TryPop(out var t))
        {
            if (!SymbolEqualityComparer.Default.Equals(t.ContainingAssembly, assembly) || !set.Add(t)) continue;
            foreach (var f in t.GetMembers().OfType<IFieldSymbol>().Where(f => f.DeclaredAccessibility == Microsoft.CodeAnalysis.Accessibility.Public))
                foreach (var ft in Named(f.Type)) todo.Push(ft);
        }
        return set;
    }

    static IEnumerable<INamedTypeSymbol> Named(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol a => Named(a.ElementType),
        INamedTypeSymbol n => n.TypeArguments.SelectMany(Named).Prepend(n.OriginalDefinition),
        _ => [],
    };

    static string? Namespace(INamedTypeSymbol type) => type.ContainingNamespace is { IsGlobalNamespace: false } ns ? ns.ToDisplayString() : null;

    static string MetadataName(INamedTypeSymbol type)
    {
        var outer = type.ContainingType is { } c ? MetadataName(c) + "+" : Namespace(type) is { } ns ? ns + "." : "";
        return outer + type.MetadataName;
    }

    /// <summary>For tests: the reason that a symbol is refused, or null.</summary>
    internal static ImmutableArray<string> AllowedTypeNames => [.. AllowedTypes.Order(StringComparer.Ordinal)];
}
