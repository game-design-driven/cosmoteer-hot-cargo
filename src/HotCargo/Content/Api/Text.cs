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

/// <summary>
/// Spec 2618: every token kind, in one place. A page writes a kind as {snake_case} for EventText.Fill (<see cref="Token.PageKey"/>); a
/// mission fills it in ContentObjective.Fill, and a step kind in its StepRun.Fill.
/// </summary>
internal enum TokenKey
{
    MissionSystem, Crates,
    MemShip, MemSystem, JoinDeal, OfferTechs, OfferUnits, OfferWorth, OfferValue, OfferPrice, ObPrice, ObRisk, ObQuote, ObQuoteRisk, ObSting,
    Chance, Defeated, Count, RouteHint, HeatDepth, Ship,
    Held, Need, NeedMinutes, HeldPercent, Left, Done, EmptyLeft, TimeLimitMinutes, Alive, Hull, DeadlineLeft, Ore, Mined, Goal, WithinKm, PayFactor, BoostPercent, Waves, ThroughShip,
}

/// <summary>Spec 2618: where a token can show. The content check refuses a token in the other place.</summary>
internal enum TokenUse { Mission, Page, Both }

/// <summary>Spec 2618: what the subject handle of a token must be. The content check holds it.</summary>
internal enum TokenSubject
{
    None,
    Roll,
    /// <summary>A spawn with ships: ships, a wave, an existing object, a miner or a base.</summary>
    Ships,
    /// <summary>A spawn with objects: anything but a group.</summary>
    Objects,
    /// <summary>A marker on a watched route (<see cref="Route.Watched"/>).</summary>
    WatchedMarker,
    /// <summary>A <see cref="Steps.Stay"/> step.</summary>
    Stay,
    /// <summary>A <see cref="Steps.Stay"/> step with <see cref="StayStep.LostSeconds"/>.</summary>
    StayWithLoss,
    /// <summary>A step with a <see cref="StepDef.TimeLimit"/>.</summary>
    TimeLimit,
    /// <summary>A <see cref="Steps.Reach"/> step with <see cref="ReachStep.Deadline"/>.</summary>
    Deadline,
    /// <summary>A <see cref="Spawns.Field"/> spawn.</summary>
    Field,
    /// <summary>A <see cref="Steps.Mine"/> step.</summary>
    Mine,
    /// <summary>A <see cref="Steps.Deliver"/> step with <see cref="DeliverStep.Within"/>.</summary>
    Within,
    /// <summary>A step with AtShare rows, or a <see cref="Steps.Stay"/> step with Every rows.</summary>
    Waves,
    /// <summary>A <see cref="Steps.Intercept"/> step.</summary>
    Intercept,
    /// <summary>A step with one <see cref="Orders.Boost"/> order.</summary>
    Boost,
}

/// <summary>Spec 2618: a placeholder in a <see cref="Text"/> that the runtime fills where the text shows.</summary>
public sealed class Token
{
    internal TokenKey Key { get; }
    internal TokenUse Use { get; }
    internal TokenSubject SubjectKind { get; }
    /// <summary>The handle that the token reads, if any (a roll, a spawn, a step).</summary>
    internal Handle? Subject { get; }
    /// <summary>The longest text that the token fills in, for the length check.</summary>
    internal int MaxLength { get; }

    /// <summary>The placeholder name in page text: "mem_ship".</summary>
    internal string PageKey => ContentLoader.Snake(Key.ToString());

    Token(TokenKey key, int maxLength, TokenUse use, TokenSubject subjectKind = TokenSubject.None, Handle? subject = null)
    {
        Key = key;
        MaxLength = maxLength;
        Use = use;
        SubjectKind = subjectKind;
        Subject = subject;
    }

    static Token Page(TokenKey key, int maxLength) => new(key, maxLength, TokenUse.Page);
    static Token Of(TokenKey key, int maxLength, TokenSubject kind, Handle subject) => new(key, maxLength, TokenUse.Mission, kind, subject);

    /// <summary>The name of the system where the mission is.</summary>
    public static Token MissionSystem { get; } = new(TokenKey.MissionSystem, 20, TokenUse.Mission);

    /// <summary>The live fleet tech count: "1 crate", "7 crates".</summary>
    public static Token Crates { get; } = new(TokenKey.Crates, 10, TokenUse.Both);

    // Page tokens (EventText.Fill, spec 22).
    /// <summary>The recalled ship's name, on a callback page (Recalls).</summary>
    public static Token MemShip { get; } = Page(TokenKey.MemShip, 30);
    /// <summary>Where the recalled act happened, on a callback page.</summary>
    public static Token MemSystem { get; } = Page(TokenKey.MemSystem, 20);
    /// <summary>The join deal of a callback page (JoinDeal): free, or its price, and the standing that set the odds.</summary>
    public static Token JoinDeal { get; } = Page(TokenKey.JoinDeal, 80);
    /// <summary>The techs of the page's research offer.</summary>
    public static Token OfferTechs { get; } = Page(TokenKey.OfferTechs, 60);
    /// <summary>The tech units of the page's research trade: "2 crates".</summary>
    public static Token OfferUnits { get; } = Page(TokenKey.OfferUnits, 10);
    /// <summary>The tech value of those units.</summary>
    public static Token OfferWorth { get; } = Page(TokenKey.OfferWorth, 10);
    /// <summary>The research value of the offer.</summary>
    public static Token OfferValue { get; } = Page(TokenKey.OfferValue, 10);
    /// <summary>A research sale's price.</summary>
    public static Token OfferPrice { get; } = Page(TokenKey.OfferPrice, 10);
    /// <summary>Off the Books (spec 1802): the price per crate at the pending station.</summary>
    public static Token ObPrice { get; } = Page(TokenKey.ObPrice, 10);
    /// <summary>Off the Books: the sting risk per crate at the pending station.</summary>
    public static Token ObRisk { get; } = Page(TokenKey.ObRisk, 5);
    /// <summary>Off the Books: the quoted price of the meet.</summary>
    public static Token ObQuote { get; } = Page(TokenKey.ObQuote, 10);
    /// <summary>Off the Books: the quoted risk of the meet.</summary>
    public static Token ObQuoteRisk { get; } = Page(TokenKey.ObQuoteRisk, 5);
    /// <summary>Off the Books: the sting result line.</summary>
    public static Token ObSting { get; } = Page(TokenKey.ObSting, 60);

    // Mission tokens: they read a handle of the same mission (spec 2618).
    /// <summary>The live chance of a roll, as a whole percent with a % sign.</summary>
    public static Token ChanceOf(Roll roll) => Of(TokenKey.Chance, 4, TokenSubject.Roll, roll);

    /// <summary>How many ships of a spawn are out of the fight, and how many it has: "1/2".</summary>
    public static Token Defeated(Spawn spawn) => Of(TokenKey.Defeated, 5, TokenSubject.Ships, spawn);

    /// <summary>How many objects a spawn of the mission has: its ships, or the objects of a marker spawn.</summary>
    public static Token Count(Spawn spawn) => Of(TokenKey.Count, 3, TokenSubject.Objects, spawn);

    /// <summary>Spec 1890: the mood line of a watched route by its main danger (a marker with Route.Watched).</summary>
    public static Token RouteHint(Spawn marker) => Of(TokenKey.RouteHint, 80, TokenSubject.WatchedMarker, marker);

    /// <summary>The heat zone depth at a spawn, as a whole percent (spec 223); "?" while the players are in another system.</summary>
    public static Token HeatDepth(Spawn place) => Of(TokenKey.HeatDepth, 3, TokenSubject.Objects, place);

    /// <summary>The name of the first ship of a spawn.</summary>
    public static Token Ship(Spawn spawn) => Of(TokenKey.Ship, 30, TokenSubject.Ships, spawn);

    /// <summary>How many ships of a spawn are alive.</summary>
    public static Token Alive(Spawn spawn) => Of(TokenKey.Alive, 3, TokenSubject.Ships, spawn);

    /// <summary>The hull share in percent of the first ship of a spawn (its parts' health); "?" while the ship is not live.</summary>
    public static Token Hull(Spawn spawn) => Of(TokenKey.Hull, 3, TokenSubject.Ships, spawn);

    /// <summary>The icon and plural name of the ore of a field.</summary>
    public static Token Ore(Spawn field) => Of(TokenKey.Ore, 20, TokenSubject.Field, field);

    // Step tokens: the state of a running step (spec 2618). Before the step runs they show its start values.
    /// <summary>Whole seconds held at the current object of a Stay.</summary>
    public static Token Held(Step stay) => Of(TokenKey.Held, 4, TokenSubject.Stay, stay);
    /// <summary>Whole seconds that each object of a Stay needs.</summary>
    public static Token Need(Step stay) => Of(TokenKey.Need, 4, TokenSubject.Stay, stay);
    /// <summary>The seconds that each object of a Stay needs, in whole minutes (rounded).</summary>
    public static Token NeedMinutes(Step stay) => Of(TokenKey.NeedMinutes, 3, TokenSubject.Stay, stay);
    /// <summary>Whole percent of the current object of a Stay.</summary>
    public static Token HeldPercent(Step stay) => Of(TokenKey.HeldPercent, 3, TokenSubject.Stay, stay);
    /// <summary>Time left at the current object of a Stay, as m:ss.</summary>
    public static Token Left(Step stay) => Of(TokenKey.Left, 5, TokenSubject.Stay, stay);
    /// <summary>Objects of a Stay that are done, of all: "1/3".</summary>
    public static Token Done(Step stay) => Of(TokenKey.Done, 5, TokenSubject.Stay, stay);
    /// <summary>Time until an empty Stay is lost, as m:ss.</summary>
    public static Token EmptyLeft(Step stay) => Of(TokenKey.EmptyLeft, 5, TokenSubject.StayWithLoss, stay);
    /// <summary>The time limit of a step in whole minutes.</summary>
    public static Token TimeLimitMinutes(Step step) => Of(TokenKey.TimeLimitMinutes, 3, TokenSubject.TimeLimit, step);
    /// <summary>Time until the deadline of a Reach, as m:ss.</summary>
    public static Token DeadlineLeft(Step reach) => Of(TokenKey.DeadlineLeft, 5, TokenSubject.Deadline, reach);
    /// <summary>The ore of the goal in the miner's hold of a Mine.</summary>
    public static Token Mined(Step mine) => Of(TokenKey.Mined, 3, TokenSubject.Mine, mine);
    /// <summary>The ore goal of a Mine; "?" until the miner was first live.</summary>
    public static Token Goal(Step mine) => Of(TokenKey.Goal, 3, TokenSubject.Mine, mine);
    /// <summary>The Within distance of a Deliver in km, with one decimal ("3.5").</summary>
    public static Token WithinKm(Step deliver) => Of(TokenKey.WithinKm, 5, TokenSubject.Within, deliver);
    /// <summary>The money factor of a step with a Boost order now, with two decimals ("1.25").</summary>
    public static Token PayFactor(Step step) => Of(TokenKey.PayFactor, 5, TokenSubject.Boost, step);
    /// <summary>The pay that one click of the step's Boost order adds, as a whole percent.</summary>
    public static Token BoostPercent(Step step) => Of(TokenKey.BoostPercent, 4, TokenSubject.Boost, step);
    /// <summary>How many waves the step sends: one for each AtShare row, and for each Every row of a Stay its intervals in the held time.</summary>
    public static Token Waves(Step step) => Of(TokenKey.Waves, 3, TokenSubject.Waves, step);
    /// <summary>The name of the convoy ship that got through an Intercept. Only its <see cref="InterceptStep.Through"/> line has it.</summary>
    public static Token ThroughShip(Step intercept) => Of(TokenKey.ThroughShip, 30, TokenSubject.Intercept, intercept);
}
