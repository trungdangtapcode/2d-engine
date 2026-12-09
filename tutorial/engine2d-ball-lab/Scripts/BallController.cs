using System.Numerics;
using Engine2D.Core;

[GameScript("lab.ball")]
public sealed class BallController : IGameScript
{
    [SceneProperty(
        DisplayName = "Move speed",
        Description = "Horizontal speed in pixels per second.",
        Min = 0,
        Max = 600)]
    public float MoveSpeed { get; set; } = 220;

    [SceneProperty(
        DisplayName = "Mouse push impulse",
        Description = "Impulse toward the pointer in engine pixel-mass units.",
        Min = 0,
        Max = 300)]
    public float MousePushImpulse { get; set; } = 55;

    public void OnUpdate(GameContext context, float deltaTime)
    {
        if (context.Input.WasPressed(GameKey2D.R))
        {
            context.RequestRestart();
            return;
        }

        bool right = context.Input.IsDown(GameKey2D.Right)
            || context.Input.IsDown(GameKey2D.D);
        bool left = context.Input.IsDown(GameKey2D.Left)
            || context.Input.IsDown(GameKey2D.A);
        float direction = (right ? 1 : 0) - (left ? 1 : 0);
        if (context.Entity.Rigidbody is { } body)
        {
            if (direction != 0)
                body.LinearVelocity = new(direction * MoveSpeed,
                    body.LinearVelocity.Y);

            PointerSnapshot2D pointer = context.Input.Pointer;
            if (pointer.WasPressed(PointerButton2D.Left)
                && pointer.WorldPosition is Vector2 target)
            {
                Vector2 offset = target - context.Entity.Position;
                if (offset.LengthSquared() > 1)
                    context.ApplyImpulse(Vector2.Normalize(offset) * MousePushImpulse);
            }
        }
    }
}
