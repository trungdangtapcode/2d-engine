using System.Text.Json.Serialization;

namespace Platformer.Core;

/// <summary>A rectangle in world pixels. X and Y locate its top-left corner.</summary>
public readonly record struct Box(float X, float Y, float Width, float Height)
{
    [JsonIgnore]
    public float Right => X + Width;

    [JsonIgnore]
    public float Bottom => Y + Height;

    public bool Overlaps(Box other) =>
        X < other.Right && Right > other.X && Y < other.Bottom && Bottom > other.Y;
}

public sealed class Level
{
    public const int WorldWidth = 960;
    public const int WorldHeight = 540;
    public const int PlayerWidth = 30;
    public const int PlayerHeight = 54;

    [JsonRequired]
    public int Version { get; set; } = 1;

    [JsonRequired]
    public string Name { get; set; } = "First Steps";

    public float SpawnX { get; set; } = 85;
    public float SpawnY { get; set; } = 423;

    [JsonRequired]
    public Box Goal { get; set; }

    [JsonRequired]
    public List<Box> Platforms { get; set; } = [];

    public List<Box> Coins { get; set; } = [];
    public List<Box> Hazards { get; set; } = [];
    public List<Box> Checkpoints { get; set; } = [];

    public Box SpawnBox() => new(SpawnX, SpawnY, PlayerWidth, PlayerHeight);

    internal static Box CheckpointSpawn(Box checkpoint) =>
        new(checkpoint.X + (checkpoint.Width - PlayerWidth) / 2,
            checkpoint.Bottom - PlayerHeight, PlayerWidth, PlayerHeight);

    public void Validate()
    {
        if (Version != 1) throw new InvalidDataException($"Unsupported level version: {Version}.");
        if (string.IsNullOrWhiteSpace(Name)) throw new InvalidDataException("Enter a level name.");
        CheckBox(Goal, "Goal");
        CheckList(Platforms, "Platform");
        CheckList(Coins, "Coin");
        CheckList(Hazards, "Hazard");
        CheckList(Checkpoints, "Checkpoint");
        CheckSpawn(SpawnBox(), "Spawn");
        foreach (Box checkpoint in Checkpoints)
            CheckSpawn(CheckpointSpawn(checkpoint), "Checkpoint spawn");
    }

    private void CheckSpawn(Box player, string label)
    {
        CheckBox(player, label);
        if (Platforms.Any(player.Overlaps) || Hazards.Any(player.Overlaps))
            throw new InvalidDataException($"{label} must leave room for the player outside platforms and hazards.");
    }

    private static void CheckList(List<Box> boxes, string label)
    {
        if (boxes is null) throw new InvalidDataException($"Missing {label.ToLowerInvariant()} list.");
        foreach (Box box in boxes)
            CheckBox(box, label);
    }

    private static void CheckBox(Box box, string label)
    {
        if (!float.IsFinite(box.X) || !float.IsFinite(box.Y) ||
            !float.IsFinite(box.Width) || !float.IsFinite(box.Height) ||
            box.X < 0 || box.Y < 0 || box.Width < 1 || box.Height < 1 ||
            box.Right > WorldWidth || box.Bottom > WorldHeight)
            throw new InvalidDataException($"{label} must be a positive rectangle inside the level.");
    }
}
