namespace Platformer.Core;

public enum PlayState
{
    Running,
    Won,
    Lost
}

/// <summary>A private copy of the level and the state of one play session.</summary>
public sealed class Game : IDisposable
{
    public const double StepSeconds = 1.0 / 60;
    public const int StartingLives = 3;
    private const float Speed = 240;
    private const float Acceleration = 1600;
    private const float Gravity = 1200;
    private const float JumpSpeed = 480;
    private const float FallSpeed = 900;
    private const float ContactTolerance = 0.001f;

    private readonly List<Box> coins;
    private readonly IPlayerMotion? motion;
    private Box respawn;
    private float velocityX;
    private float velocityY;
    private double accumulated;
    private bool pendingJump;
    private bool disposed;

    public Game(Level level) : this(level, createMotion: null)
    {
    }

    /// <summary>Creates a session with a collision provider for its frozen platform list.</summary>
    public Game(Level level, Func<IReadOnlyList<Box>, IPlayerMotion>? createMotion)
    {
        level.Validate();
        Platforms = Array.AsReadOnly(level.Platforms.ToArray());
        Hazards = Array.AsReadOnly(level.Hazards.ToArray());
        Checkpoints = Array.AsReadOnly(level.Checkpoints.ToArray());
        coins = new List<Box>(level.Coins);
        RemainingCoins = coins.AsReadOnly();
        Goal = level.Goal;
        respawn = Player = level.SpawnBox();
        Grounded = TouchesGround(Player);
        motion = createMotion?.Invoke(Platforms);
    }

    public Box Player { get; private set; }
    public Box Goal { get; }
    public Box? ActiveCheckpoint { get; private set; }
    public IReadOnlyList<Box> Platforms { get; }
    public IReadOnlyList<Box> Hazards { get; }
    public IReadOnlyList<Box> Checkpoints { get; }
    public IReadOnlyList<Box> RemainingCoins { get; }
    public int Lives { get; private set; } = StartingLives;
    public int Score { get; private set; }
    public bool Grounded { get; private set; }
    public PlayState State { get; private set; } = PlayState.Running;

    /// <summary>Feed real elapsed seconds and one jump edge. The core uses fixed simulation steps.</summary>
    public void Advance(double elapsedSeconds, bool left, bool right, bool jumpPressed)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        if (State != PlayState.Running) return;

        // Retain a key edge even when the next UI timer event is shorter than a simulation step.
        pendingJump |= jumpPressed;
        accumulated += Math.Min(elapsedSeconds, 5 * StepSeconds);
        int direction = (right ? 1 : 0) - (left ? 1 : 0);
        while (accumulated >= StepSeconds && State == PlayState.Running)
        {
            accumulated -= StepSeconds;
            bool jump = pendingJump;
            pendingJump = false;
            Step(direction, jump);
        }
    }

    public void ClearPendingInput() => pendingJump = false;

    private void Step(int direction, bool jump)
    {
        const float seconds = (float)StepSeconds;
        float target = direction * Speed;
        velocityX += Math.Clamp(target - velocityX, -Acceleration * seconds, Acceleration * seconds);
        if (jump && Grounded)
            velocityY = -JumpSpeed;
        velocityY = Math.Min(FallSpeed, velocityY + Gravity * seconds);
        if (motion is null)
        {
            MoveHorizontal(velocityX * seconds);
            MoveVertical(velocityY * seconds);
        }
        else
        {
            PlayerMotionResult result = motion.Move(Player, velocityX, velocityY, seconds);
            (Player, velocityX, velocityY, Grounded) =
                (result.Player, result.VelocityX, result.VelocityY, result.Grounded);
        }
        ProcessContacts();
    }

    private void MoveHorizontal(float delta)
    {
        if (delta == 0) return;
        float desired = Player.X + delta;
        float x = Math.Clamp(desired, 0, Level.WorldWidth - Player.Width);
        foreach (Box solid in Platforms)
        {
            if (Player.Bottom <= solid.Y || Player.Y >= solid.Bottom) continue;
            if (delta > 0 && Player.Right <= solid.X && x + Player.Width > solid.X)
                x = solid.X - Player.Width;
            else if (delta < 0 && Player.X >= solid.Right && x < solid.Right)
                x = solid.Right;
        }
        if (x != desired) velocityX = 0;
        Player = Player with { X = x };
    }

    private void MoveVertical(float delta)
    {
        float desired = Player.Y + delta;
        float y = Math.Max(0, desired);
        Grounded = false;
        foreach (Box solid in Platforms)
        {
            if (!HorizontallyOverlaps(Player, solid)) continue;
            if (delta >= 0 && Player.Bottom <= solid.Y + ContactTolerance &&
                y + Player.Height >= solid.Y)
            {
                y = solid.Y - Player.Height;
                Grounded = true;
            }
            else if (delta < 0 && Player.Y >= solid.Bottom && y < solid.Bottom)
                y = solid.Bottom;
        }
        if (y != desired || Grounded) velocityY = 0;
        Player = Player with { Y = y };
    }

    private void ProcessContacts()
    {
        if (Player.Y >= Level.WorldHeight || Hazards.Any(Player.Overlaps))
        {
            Lives--;
            if (Lives == 0)
            {
                State = PlayState.Lost;
                return;
            }

            Player = respawn;
            velocityX = velocityY = 0;
            Grounded = TouchesGround(Player);
            return;
        }

        Score += 10 * coins.RemoveAll(Player.Overlaps);
        foreach (Box checkpoint in Checkpoints)
        {
            if (!Player.Overlaps(checkpoint)) continue;
            respawn = Level.CheckpointSpawn(checkpoint);
            ActiveCheckpoint = checkpoint;
            break;
        }

        if (coins.Count == 0 && Player.Overlaps(Goal))
            State = PlayState.Won;
    }

    private bool TouchesGround(Box player) => Platforms.Any(solid =>
        HorizontallyOverlaps(player, solid) && Math.Abs(player.Bottom - solid.Y) <= ContactTolerance);

    private static bool HorizontallyOverlaps(Box a, Box b) => a.X < b.Right && a.Right > b.X;

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        motion?.Dispose();
    }
}
