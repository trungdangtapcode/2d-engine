using System.Numerics;
using Engine2D.Core;

[GameScript("bell.beetle")]
public sealed class Beetle : IGameScript
{
    [SceneProperty(DisplayName = "Patrol radius", Min = 0, Max = 800)]
    public float Radius { get; set; } = 64;

    [SceneProperty(DisplayName = "Patrol speed", Min = 0, Max = 400)]
    public float Speed { get; set; } = 64;

    private float origin, time;
    private int direction = -1;

    public void OnStart(GameContext context) => origin = context.Entity.Position.X;

    public void OnUpdate(GameContext context, float deltaTime)
    {
        time += deltaTime;
        var beetle = context.Entity;
        if (beetle.Position.X < origin - Radius) direction = 1;
        if (beetle.Position.X > origin + Radius) direction = -1;
        if (beetle.Rigidbody is { } body)
            body.LinearVelocity = new Vector2(Radius == 0 ? 0 : direction * Speed, 0);
        if (beetle.Sprite is { } sprite) sprite.AssetPath = $"Assets/Beetle{(int)(time * 7) % 2}.png";
    }
}
