using HotCargo.Content;
[assembly: ContentApi(1, 0)]
// A game ID that content makes itself: the loaded rules never check it, so the content rules refuse it.
sealed class Bad : Story
{
    readonly Spawn site = new();
    public override void Define() => site.Is(Spawns.Marker(new DoodadId("cosmoteer.poi_target_areaa"), size: 100, hidden: false));
}
