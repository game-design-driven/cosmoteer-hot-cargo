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

    // Page tokens (EventText.Fill, spec 22). The content check refuses one outside its page context (spec 2618).
    /// <summary>The recalled ship's name, on a callback page (Recalls).</summary>
    public static Token MemShip { get; } = new("mem_ship", 30);
    /// <summary>Where the recalled act happened, on a callback page.</summary>
    public static Token MemSystem { get; } = new("mem_system", 20);
    /// <summary>The join deal of a callback page (JoinDeal): free, or its price, and the standing that set the odds.</summary>
    public static Token JoinDeal { get; } = new("join_deal", 80);
    /// <summary>The techs of the page's research offer.</summary>
    public static Token OfferTechs { get; } = new("offer_techs", 60);
    /// <summary>The tech units of the page's research trade: "2 crates".</summary>
    public static Token OfferUnits { get; } = new("offer_units", 10);
    /// <summary>The tech value of those units.</summary>
    public static Token OfferWorth { get; } = new("offer_worth", 10);
    /// <summary>The research value of the offer.</summary>
    public static Token OfferValue { get; } = new("offer_value", 10);
    /// <summary>A research sale's price.</summary>
    public static Token OfferPrice { get; } = new("offer_price", 10);
    /// <summary>Off the Books (spec 1802): the price per crate at the pending station.</summary>
    public static Token ObPrice { get; } = new("ob_price", 10);
    /// <summary>Off the Books: the sting risk per crate at the pending station.</summary>
    public static Token ObRisk { get; } = new("ob_risk", 5);
    /// <summary>Off the Books: the quoted price of the meet.</summary>
    public static Token ObQuote { get; } = new("ob_quote", 10);
    /// <summary>Off the Books: the quoted risk of the meet.</summary>
    public static Token ObQuoteRisk { get; } = new("ob_quote_risk", 5);
    /// <summary>Off the Books: the sting result line.</summary>
    public static Token ObSting { get; } = new("ob_sting", 60);

    /// <summary>The live chance of a roll, as a whole percent with a % sign.</summary>
    public static Token ChanceOf(Roll roll) => new("chance", 4, roll);

    /// <summary>How many ships of a spawn are out of the fight, and how many it has: "1/2".</summary>
    public static Token Defeated(Spawn spawn) => new("defeated", 5, spawn);

    // Step tokens: the state of a running step (spec 2618). Before the step runs they show its start values.
    /// <summary>Whole seconds held at the current object of a Stay.</summary>
    public static Token Held(Step stay) => new("held", 4, stay);
    /// <summary>Whole seconds that each object of a Stay needs.</summary>
    public static Token Need(Step stay) => new("need", 4, stay);
    /// <summary>Whole percent of the current object of a Stay.</summary>
    public static Token HeldPercent(Step stay) => new("held_percent", 3, stay);
    /// <summary>Time left at the current object of a Stay, as m:ss.</summary>
    public static Token Left(Step stay) => new("left", 5, stay);
    /// <summary>Objects of a Stay that are done, of all: "1/3".</summary>
    public static Token Done(Step stay) => new("done", 5, stay);
    /// <summary>Time until an empty Stay is lost, as m:ss.</summary>
    public static Token EmptyLeft(Step stay) => new("empty_left", 5, stay);
    /// <summary>How many objects a spawn of the mission has: its ships, or the objects of a marker spawn.</summary>
    public static Token Count(Spawn spawn) => new("count", 3, spawn);
    /// <summary>The time limit of a step in whole minutes.</summary>
    public static Token TimeLimitMinutes(Step step) => new("time_limit_minutes", 3, step);
    /// <summary>Spec 1890: the mood line of a watched route by its main danger (a marker with Route.Watched).</summary>
    public static Token RouteHint(Spawn marker) => new("route_hint", 80, marker);
    /// <summary>The heat zone depth at a spawn, as a whole percent (spec 223).</summary>
    public static Token HeatDepth(Spawn place) => new("heat_depth", 3, place);

    /// <summary>A mission token: the name of the first ship of a ship spawn.</summary>
    public static Token Ship(Spawn spawn) => new("ship", 30, spawn);
}
