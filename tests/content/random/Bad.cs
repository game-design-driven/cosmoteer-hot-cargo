using HotCargo.Content;
[assembly: ContentApi(1, 0)]
sealed class Bad : Story
{
    public override void Define() { _ = new System.Random().Next(); }
}
