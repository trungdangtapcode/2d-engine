namespace Platformer.Core;

public static class DemoLevels
{
    // Adapted from Ember's First Steps. Merge neighboring solid tiles into boxes
    // and convert center-based entity positions to top-left world coordinates.
    public static Level FirstSteps() => new()
    {
        Goal = new(891, 416, 38, 64),
        Platforms =
        [
            new(0, 480, 960, 60),
            new(160, 416, 192, 32),
            new(480, 352, 192, 32),
            new(704, 288, 160, 32)
        ],
        Coins = [new(269, 369, 22, 22)],
        Hazards = [new(619, 454, 92, 28)],
        Checkpoints = [new(785, 230, 30, 42)]
    };

    public static Level SecondLevel() => new()
    {
        Name = "Gap Crossing",
        SpawnX = 48,
        SpawnY = 426,
        Platforms = [new(0, 480, 375, 60), new(505, 480, 455, 60)],
        Goal = new(891, 416, 38, 64)
    };
}
