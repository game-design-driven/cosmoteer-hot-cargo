using HotCargo.Content;
[assembly: ContentApi(1, 0)]
sealed class Bad : Story
{
    public override void Define() { int n = 3; string s = $"{n} crates"; _ = s; }
}
