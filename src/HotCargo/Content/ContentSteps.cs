using System.Globalization;
using Cosmoteer;
using Cosmoteer.Data;
using Cosmoteer.GalaxyMap;
using Cosmoteer.Game.Multiplayer;
using Cosmoteer.Game;
using Cosmoteer.Generators.Simulation;
using Cosmoteer.Modes.Career;
using Cosmoteer.Modes.Career.Missions;
using Cosmoteer.Modes.Career.Missions.Objectives;
using Cosmoteer.Modes.Career.Missions.Rewards;
using Cosmoteer.Simulation;
using Cosmoteer.Simulation.Doodads;
using Cosmoteer.Ships;
using Halfling;
using Halfling.Geometry;
using Halfling.Gui.Components.Text;
using Halfling.PortableHashing;
using Halfling.Random;
using Halfling.Serialization;
using Halfling.Serialization.Generic;
using HotCargo.Core;
using VanillaMission = Cosmoteer.Modes.Career.Missions.Mission;
using HotCargo.Ux;

namespace HotCargo.Content;

/// <summary>
/// Spec 2633: a run of content steps in the objective tree of a content mission (a track). Vanilla registers it when its turn in the tree
/// comes, and the tree goes on when it completes. It saves only its step index: the mission's <see cref="ContentObjective"/> holds the
/// rest of the state and runs the steps.
/// </summary>
[ReflectiveSerialization(Explicit = true)]
[SerialDerivedType(TypeName = "HotCargoContentSteps")]
internal sealed class ContentSteps : Objective, Missions.IGuardJob, Missions.IMeetingEscort, Missions.IMissionMarkers, Missions.Mechanics.ILeaveEarly
{
    [ReflectiveSerialization(Explicit = true)]
    [SerialDerivedType(TypeName = "HotCargoContentSteps")]
    [TrackMultipleReferences]
    [ReflectivePortableHashing(Explicit = true)]
    public sealed class Spawner : ObjectiveSpawner
    {
        /// <summary>The index of the track in the mission's step tree.</summary>
        [Serialize, PortableHash] public int Track;

        public override Objective? CreateObjectiveImpl(SimRoot sim, VanillaMission mission, Rand rand, SpawnedObjectCollection objects, Vector2 loc, out bool invalid)
        {
            invalid = false;
            return new ContentSteps { Track = Track };
        }
    }

    [Serialize] public int Track { get; private set; }
    /// <summary>The index of the running step in the track.</summary>
    [Serialize(Optional = true)] public int StepIndex { get; internal set; }
    /// <summary>The runtime of the running step with its state (spec 2630); null until the step first runs.</summary>
    [Serialize(Optional = true)] public StepRun? Run { get; internal set; }

    /// <summary>The mission's content objective. It sets this when it is made or read, before anything asks the track.</summary>
    internal ContentObjective? Owner { get; set; }
    ContentObjective RequireOwner => Owner ?? throw new InvalidOperationException($"content track {Track}: no content objective above it");

    /// <summary>The text of the shown lines. UI state, not saved: a new text rebuilds the lines.</summary>
    internal string? ShownLines { get; set; }

    ContentSteps() { }

    [GenericConstructor]
    ContentSteps(GenericSerialReader reader) => reader.ReflectiveRead(this);

    public override string ScriptTypeName => "HotCargoContentSteps";

    public override void GetIntegrityHash(IntegrityHash iHash)
    {
        base.GetIntegrityHash(iHash);
        // The track, its step index, and the kind and state of its running step.
        ContentIntegrity.Add(iHash, this);
    }

    public override int GetTypeIntegrityHash() => 0x4843_5354; // "HCST"

    public override Range<int>? GetTierRange(SimRoot curSim) => null;

    public override MapNode? GetFirstMapNode(GameRoot game) => game.Map.Nodes[RequireOwner.NodeId];

    public override Circle? GetAreaLocation(GameRoot game) => RequireOwner.AreaOf(this, game);

    public override bool IsShipAssociated(MetaShip ship) => RequireOwner.IsShipAssociated(this, ship);

    public override void GetDisplayLinesImpl(List<DisplayLine> lines, GameRoot game, CompletionState parentState)
    {
        int first = lines.Count;
        RequireOwner.LinesOf(this, lines, game);
        if (lines.Count > first) lines[first] = lines[first] with { CanFocus = CanFocusDisplayLine, OnFocused = OnDisplayLineFocused };
    }

    Missions.FocusTarget? FocusOf(GameRoot game) => Completion == CompletionState.InProgress && Run is { } run ? run.Focus(RequireOwner.Context(this, game)) : null;

    public override bool CanFocusDisplayLine(GameRoot game) => FocusOf(game) is { } f && Missions.MissionFocus.CanFocus(game, f);

    public override void OnDisplayLineFocused(GameRoot game)
    {
        if (FocusOf(game) is { } f) Missions.MissionFocus.Focus(game, f);
    }

    /// <summary>Spec 1850 to 1855: the ship of a running Meet, or of a Deliver whose role escorts it (the guard rule and the raider focus).</summary>
    public ObjectiveTargetShip? Escort =>
        Completion == CompletionState.InProgress && Mission is { } m && Run is { } run ? run.EscortShip(RequireOwner.Context(this, m.Game)) : null;

    public Vector2? Way => Completion == CompletionState.InProgress && Mission is { } m && Run is { } run ? run.Way(RequireOwner.Context(this, m.Game)) : null;

    public bool Waiting => Completion == CompletionState.InProgress && Run is { Waiting: true };

    public void Depart(SimRoot sim, int playerIndex) =>
        (Run ?? throw new InvalidOperationException($"content track {Track}: no step runs")).Depart(RequireOwner.Context(this, sim.RequireGame()), playerIndex);

    /// <summary>The guard state of the running step's role; empty for a step without the guard rule.</summary>
    public Missions.EscortGuardState Guard => Run?.Guard ?? new();

    /// <summary>Spec 2677: the running step keeps a ship or a place alive.</summary>
    public bool Guards => Completion == CompletionState.InProgress && Mission is { } m && Run is { } run && run.Guards(RequireOwner.Context(this, m.Game));

    /// <summary>The context of the running step, or null when none runs.</summary>
    StepContext? RunContext => Completion == CompletionState.InProgress && Mission is { } m && Run is not null ? RequireOwner.Context(this, m.Game) : null;

    /// <summary>Spec 141: the share of the pay that leaving the running step now keeps.</summary>
    public float EarnedFraction(GameRoot game) => RunContext is { } c ? Run!.Earned(c) : 0f;

    public float PayFactor => RunContext is { } c ? Run!.PayFactor(c) : 1f;

    public void Leave(SimRoot sim, int playerIndex)
    {
        if (RunContext is { } c) Run!.Leave(c, playerIndex);
    }

    /// <summary>C4: the markers of the running step go with the track, also when the mission leaves the log.</summary>
    public IEnumerable<ObjectID> MarkerIds => Run?.Markers ?? [];

    internal void Changed() => OnDisplayLinesChanged();

    /// <summary>Ends the track. It holds no rewards: the pay is on the content objective.</summary>
    internal void End() => Complete();
}
