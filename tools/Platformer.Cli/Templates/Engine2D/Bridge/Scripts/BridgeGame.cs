using System.Numerics;
using Engine2D.Core;

public sealed class BridgeRunState
{
    public int BeaconCount { get; set; }
    public bool Won { get; set; }
    public bool Lost { get; set; }
    public bool Grounded { get; set; }

    public void Reset()
    {
        BeaconCount = 0;
        Won = false;
        Lost = false;
        Grounded = false;
    }
}

[GameScript("bridge.player")]
public sealed class BridgePlayerController(BridgeRunState state) : IGameScript
{
    [SceneProperty(DisplayName = "Run speed", Description = "Horizontal speed in world pixels per second.", Min = 0, Max = 800)]
    public float MoveSpeed { get; set; } = 260;

    [SceneProperty(DisplayName = "Jump speed", Description = "Initial upward velocity in world pixels per second.", Min = 0, Max = 900)]
    public float JumpSpeed { get; set; } = 520;

    public void OnStart(GameContext context) => state.Reset();

    public void OnUpdate(GameContext context, float deltaTime)
    {
        if (context.Input.WasPressed(GameKey2D.R))
        {
            context.RequestRestart();
            return;
        }

        state.Grounded = context.GetContacts().Any(contact => contact.NormalTowardOther.Y > 0.45f);
        if (state.Won || state.Lost) return;

        float horizontal = (context.Input.IsDown(GameKey2D.Right) || context.Input.IsDown(GameKey2D.D) ? 1 : 0)
            - (context.Input.IsDown(GameKey2D.Left) || context.Input.IsDown(GameKey2D.A) ? 1 : 0);
        Rigidbody2D? body = context.Entity.Rigidbody;
        if (body is not null)
        {
            float vertical = state.Grounded && context.Input.WasPressed(GameKey2D.Space)
                ? -JumpSpeed
                : body.LinearVelocity.Y;
            body.LinearVelocity = new Vector2(horizontal * MoveSpeed, vertical);
        }

        if (context.Entity.Position.Y > context.Scene.Size.Y + 100)
        {
            state.Lost = true;
            if (body is not null) body.LinearVelocity = Vector2.Zero;
            if (context.Entity.Sprite is { } sprite) sprite.Tint = new Vector4(1, 0.22f, 0.18f, 1);
        }
    }
}

[GameScript("bridge.beacon")]
public sealed class BridgeBeacon(BridgeRunState state) : IGameScript
{
    [SceneProperty(DisplayName = "Player entity", Description = "Stable scene ID of the collecting player.")]
    public string PlayerEntityId { get; set; } = "player";

    [SceneProperty(DisplayName = "Beacon value", Min = 1, Max = 10)]
    public int Value { get; set; } = 1;

    public void OnUpdate(GameContext context, float deltaTime)
    {
        if (state.Won || !context.GetTriggerOverlaps().Contains(PlayerEntityId, StringComparer.Ordinal)) return;
        state.BeaconCount += Value;
        context.DestroyEntity(context.Entity.Id);
    }
}

[GameScript("bridge.exit")]
public sealed class BridgeExit(BridgeRunState state) : IGameScript
{
    [SceneProperty(DisplayName = "Player entity", Description = "Stable scene ID of the player that can use the exit.")]
    public string PlayerEntityId { get; set; } = "player";

    [SceneProperty(DisplayName = "Beacons required", Min = 0, Max = 20)]
    public int RequiredBeacons { get; set; } = 3;

    public void OnUpdate(GameContext context, float deltaTime)
    {
        if (state.Won || state.Lost || state.BeaconCount < RequiredBeacons ||
            !context.GetTriggerOverlaps().Contains(PlayerEntityId, StringComparer.Ordinal)) return;
        state.Won = true;
        if (context.Entity.Sprite is { } sprite) sprite.Tint = new Vector4(0.3f, 1, 0.56f, 1);
    }
}
