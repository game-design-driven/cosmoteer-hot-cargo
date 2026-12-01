using HotCargo.Content;
[assembly: ContentApi(1, 0)]
// The default literal makes an empty game ID that no rules checked.
sealed class Bad : Story
{
    readonly Spawn site = new();
    public override void Define()
    {
        DoodadId none = default;
        site.Is(Spawns.Marker(none, size: 100, hidden: false));
    }
}
