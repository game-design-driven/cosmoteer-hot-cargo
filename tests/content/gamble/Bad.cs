using HotCargo.Content;
[assembly: ContentApi(1, 0)]
sealed class Bad : Story
{
    readonly Page beacon = new();
    public override void Define() => beacon.Is(new()
    {
        Title = "Beacon",
        Text = "A beacon.",
        Choices =
        [
            new("Answer it.") { Outcomes = [new() { Text = "Pay.", Money = 1f }, new() { Text = "Trap.", Heat = 10f }] },
            new("Leave.") { Outcomes = [new() { Text = "You leave." }] },
        ],
    });
}
