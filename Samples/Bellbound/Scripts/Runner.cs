using System.Numerics;
using Engine2D.Core;

[GameScript("bell.runner")]
public sealed class Runner : IGameScript
{
    [SceneProperty(DisplayName = "Run speed", Min = 1, Max = 900)]
    public float Speed { get; set; } = 320;

    [SceneProperty(DisplayName = "Jump speed", Min = 1, Max = 1200)]
    public float JumpSpeed { get; set; } = 630;

    [SceneProperty(DisplayName = "Menu", ReferenceKind = ScenePropertyReferenceKind.Scene)]
    public string MenuScene { get; set; } = "menu";

    private Vector2 spawn;
    private float elapsed, grace, bufferedJump, immunity;
    private int coins, hearts = 3;
    private bool left, jumping;
    private readonly List<(Entity2D Particle, Vector2 Velocity)> sparks = [];

    public void OnStart(GameContext context)
    {
        spawn = context.Entity.Position;
        UpdateScore(context);
    }

    public void OnUpdate(GameContext context, float deltaTime)
    {
        var input = context.Input;
        if (input.WasActionPressed("menu")) { context.RequestScene(MenuScene); return; }
        if (input.WasActionPressed("restart")) { context.RequestRestart(); return; }
        if (hearts == 0) return;

        var player = context.Entity;
        var body = player.Rigidbody ?? throw new InvalidOperationException("The runner needs a dynamic body.");
        elapsed += deltaTime;
        immunity = Math.Max(0, immunity - deltaTime);
        UpdateSparks(context, deltaTime);
        if (player.Position.Y > context.Scene.Size.Y + 32)
        {
            Respawn(context);
            return;
        }

        bool grounded = false, bounced = false;
        foreach (var contact in context.GetContacts())
        {
            var other = context.Find(contact.OtherEntityId);
            if (other == null) continue;
            if (other.Groups.Contains("beetles"))
            {
                if (contact.NormalTowardOther.Y > 0.6f)
                {
                    Burst(context, other.Position);
                    context.DestroyEntity(other.Id);
                    bounced = true;
                }
                else if (immunity <= 0)
                {
                    Respawn(context);
                    return;
                }
            }
            else if (contact.NormalTowardOther.Y < -0.6f && other.Groups.Contains("crates"))
            {
                Collect(context, other);
            }
            else if (contact.NormalTowardOther.Y > 0.6f) grounded = true;
        }
        foreach (var item in context.Overlaps())
            if (item.Groups.Contains("coins")) Collect(context, item);

        // Allow a jump just after leaving an edge or just before landing.
        grace = grounded ? 0.09f : grace - deltaTime;
        bufferedJump = input.WasActionPressed("jump") ? 0.11f : bufferedJump - deltaTime;
        float vy = body.LinearVelocity.Y;
        if (bounced || (bufferedJump > 0 && grace > 0))
        {
            vy = bounced && !input.IsActionDown("jump") ? -JumpSpeed * 0.73f : -JumpSpeed;
            grace = bufferedJump = 0;
            jumping = !bounced;
            grounded = false;
        }
        if (jumping && !input.IsActionDown("jump"))
        {
            vy = Math.Max(vy, -JumpSpeed * 0.46f);
            jumping = false;
        }
        if (vy >= 0) jumping = false;

        int axis = (input.IsActionDown("right") ? 1 : 0) - (input.IsActionDown("left") ? 1 : 0);
        if (axis != 0) left = axis < 0;
        body.LinearVelocity = new(axis * Speed, vy);
        // A ledge is solid only when the runner can land on its top face.
        if (player.BoxCollider is { } box)
        {
            float feet = player.Position.Y + (box.Offset.Y + (box.Size ?? player.Size).Y / 2) * player.WorldScale;
            foreach (var ledge in context.Scene.InGroup("ledges"))
            {
                if (ledge.BoxCollider is not { } surface) continue;
                float top = ledge.Position.Y + (surface.Offset.Y - (surface.Size ?? ledge.Size).Y / 2) * ledge.WorldScale;
                surface.IsTrigger = vy < 0 || feet > top + 1;
            }
        }
        int frame = !grounded ? 3 : axis == 0 ? 0 : 1 + (int)(elapsed * 10) % 2;
        if (player.Sprite is { } sprite)
        {
            sprite.AssetPath = $"Assets/Hare{(left ? "Left" : "")}{frame}.png";
            sprite.Tint = immunity > 0 && (int)(elapsed * 12) % 2 == 0 ? new(1, 1, 1, 0.5f) : Vector4.One;
        }
        Track(context);
    }

    private static void Track(GameContext context)
    {
        var scene = context.Scene;
        if (scene.ActiveCameraEntityId is not { } id || context.Find(id) is not { } camera) return;
        float halfWidth = 480 / (camera.Camera?.Zoom ?? 1);
        float x = Math.Clamp(context.Entity.Position.X + 120, halfWidth, Math.Max(halfWidth, scene.Size.X - halfWidth));
        camera.Position = new(x, camera.Position.Y);
    }

    private void Respawn(GameContext context)
    {
        hearts--;
        UpdateScore(context);
        if (hearts == 0)
        {
            foreach (var panel in context.Scene.InGroup("game-over")) panel.Enabled = true;
            context.Entity.Sprite = null;
            context.Entity.Rigidbody = null;
            context.Entity.BoxCollider = null;
            context.SetStatusText("Out of hearts");
            return;
        }
        context.Teleport(spawn);
        context.Entity.Rigidbody!.LinearVelocity = Vector2.Zero;
        grace = bufferedJump = 0;
        immunity = 1.2f;
        jumping = left = false;
        Track(context);
    }

    private void Collect(GameContext context, Entity2D item)
    {
        Burst(context, item.Position);
        context.DestroyEntity(item.Id);
        coins++;
        UpdateScore(context);
    }

    private void UpdateScore(GameContext context)
    {
        int index = 0;
        foreach (var heart in context.Scene.InGroup("hearts"))
            if (heart.Sprite is { } icon) icon.AssetPath = index++ < hearts ? "Assets/Heart0.png" : "Assets/Heart1.png";
        foreach (var digit in context.Scene.InGroup("score"))
            if (digit.Sprite is { } number)
                number.AssetPath = $"Assets/Digit{(digit.Groups.Contains("tens") ? coins / 10 % 10 : coins % 10)}.png";
        context.SetStatusText($"{context.Scene.Name}  /  {coins} coins  /  {hearts} hearts");
    }

    private void Burst(GameContext context, Vector2 center)
    {
        for (int i = 0; i < 7; i++)
        {
            var spark = context.CreateEntity("Spark");
            spark.Position = center;
            spark.Size = new(16);
            spark.Sprite = new() { AssetPath = "Assets/Spark.png", Layer = 12 };
            float angle = i * MathF.Tau / 7;
            sparks.Add((spark, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 130));
        }
    }

    private void UpdateSparks(GameContext context, float dt)
    {
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            var (particle, velocity) = sparks[i];
            particle.Position += velocity * dt;
            particle.Size -= new Vector2(58 * dt);
            if (particle.Size.X > 0) continue;
            context.DestroyEntity(particle.Id);
            sparks.RemoveAt(i);
        }
    }
}
