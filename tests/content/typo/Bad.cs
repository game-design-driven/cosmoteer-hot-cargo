using HotCargo.Content;
[assembly: ContentApi(1, 0)]
sealed class Bad : Story
{
    readonly Spawn site = new();
    public override void Define() => site.Is(Spawns.Marker(Game.Doodads.PoiTargetAreaa, size: 100, hidden: false));
}
