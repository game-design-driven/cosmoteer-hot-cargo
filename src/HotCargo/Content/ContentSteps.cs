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
internal sealed class ContentSteps : Objective, Missions.IGuardJob, Missions.IMeetingEscort, Missions.IMissionMarkers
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

    /// <summary>The percent of the shown chance line. UI state, not saved: a new percent rebuilds the line.</summary>
    internal int ShownPercent { get; set; } = -1;

    ContentSteps() { }

    [GenericConstructor]
    ContentSteps(GenericSerialReader reader) => reader.ReflectiveRead(this);

    public override string ScriptTypeName => "HotCargoContentSteps";

    public override void GetIntegrityHash(IntegrityHash iHash)
    {
        base.GetIntegrityHash(iHash);
        Track.GetIntegrityHash(iHash);
        StepIndex.GetIntegrityHash(iHash);
        // The kind of the running step and its saved state (a run kind can have no state, so not through RunHash, which refuses that).
        ((int)ContentRuntimeModel.StableHash(Run?.GetType().Name ?? "")).GetIntegrityHash(iHash);
        if (Run is not null) ContentIntegrity.Add(iHash, Run);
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
    public ObjectiveTargetShip? Escort
    {
        get
        {
            if (Completion != CompletionState.InProgress || Mission is not { } m || Run is null) return null;
            var c = RequireOwner.Context(this, m.Game);
            return Run switch
            {
                MeetRun meet => meet.Ship(c),
                DeliverRun when c.Def is DeliverStep { Role: EscortRole or LeadRole } d => MeetRun.ShipOf(c, d.Ship),
                _ => null,
            };
        }
    }

    public Vector2? Way => Run is DeliverRun deliver && Mission is { } m ? deliver.Way(RequireOwner.Context(this, m.Game)) : null;

    public bool Waiting => Completion == CompletionState.InProgress && Run is MeetRun { Ready: false };

    public void Depart(SimRoot sim, int playerIndex) =>
        (Run as MeetRun ?? throw new InvalidOperationException($"content track {Track}: no ship waits"))
            .Depart(RequireOwner.Context(this, sim.RequireGame()), playerIndex);

    /// <summary>The guard state of a running Deliver; while the ship still meets the players, the time alone that its Deliver will have.</summary>
    public Missions.EscortGuardState Guard => Run switch
    {
        DeliverRun deliver => deliver.Guard,
        MeetRun meet when Mission is { } m => new() { LostSeconds = meet.NextLostSeconds(RequireOwner.Context(this, m.Game)) },
        _ => new(),
    };

    /// <summary>Spec 2677: the running step keeps a ship or a place alive.</summary>
    public bool Guards => Completion == CompletionState.InProgress && Mission is { } m && Run is { } run && run.Guards(RequireOwner.Context(this, m.Game));

    /// <summary>C4: the markers of the running step go with the track, also when the mission leaves the log.</summary>
    public IEnumerable<ObjectID> MarkerIds => Run?.Markers ?? [];

    internal void Changed() => OnDisplayLinesChanged();

    /// <summary>Ends the track. It holds no rewards: the pay is on the content objective.</summary>
    internal void End() => Complete();
}
