using System.Runtime.CompilerServices;

namespace HotCargo.Content;

/// <summary>
/// Spec 2618: player text with typed tokens. Write an interpolated string: <c>$"Find the stash in {Token.MissionSystem}."</c>.
/// Only tokens can go into the holes, so a number never gets formatted in the culture of one machine. The text keeps each token
/// and fills it where the text shows.
/// </summary>
[InterpolatedStringHandler]
public sealed class Text
{
    readonly List<object> _parts;

    /// <summary>The compiler calls this for an interpolated string. Content does not call it.</summary>
    public Text(int literalLength, int formattedCount) => _parts = new List<object>(formattedCount * 2 + 1);

    Text(string literal) => _parts = [literal];

    public void AppendLiteral(string literal) => _parts.Add(literal);

    public void AppendFormatted(Token token) => _parts.Add(token);

    public static implicit operator Text(string literal) => new(literal);

    /// <summary>Literals (string) and tokens, in order.</summary>
    internal IReadOnlyList<object> Parts => _parts;

    internal IEnumerable<Token> Tokens => _parts.OfType<Token>();

    /// <summary>The text with each token replaced by <paramref name="fill"/>.</summary>
    internal string Render(Func<Token, string> fill) => string.Concat(_parts.Select(p => p as string ?? fill((Token)p)));

    /// <summary>The longest form of the text, with each token at its longest value (spec 2662).</summary>
    internal int MaxLength => _parts.Sum(p => p is string s ? s.Length : ((Token)p).MaxLength);
}

/// <summary>Spec 2618: a placeholder in a <see cref="Text"/> that the runtime fills where the text shows.</summary>
public sealed class Token
{
    internal string Key { get; }
    /// <summary>The handle that the token reads, if any (a roll, a spawn).</summary>
    internal Handle? Subject { get; }
    /// <summary>The longest text that the token fills in, for the length check.</summary>
    internal int MaxLength { get; }

    Token(string key, int maxLength, Handle? subject = null)
    {
        Key = key;
        MaxLength = maxLength;
        Subject = subject;
    }

    /// <summary>The name of the system where the mission is.</summary>
    public static Token MissionSystem { get; } = new("mission_system", 20);

    /// <summary>The live fleet tech count: "1 crate", "7 crates".</summary>
    public static Token Crates { get; } = new("crates", 10);

    /// <summary>The live chance of a roll, as a whole percent with a % sign.</summary>
    public static Token ChanceOf(Roll roll) => new("chance", 4, roll);

    /// <summary>How many ships of a spawn are out of the fight, and how many it has: "1/2".</summary>
    public static Token Defeated(Spawn spawn) => new("defeated", 5, spawn);
}
