using Platformer.Core;
using Platformer.Physics;

namespace Platformer.Workshop;

/// <summary>Owns the authored level and the optional Box2D-backed play session.</summary>
public sealed class PlatformerSession : IDisposable
{
    private bool disposed;

    public Level Level { get; private set; } = DemoLevels.FirstSteps();
    public Game? Game { get; private set; }

    public void UseLevel(Level level)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(level);
        level.Validate();
        Stop();
        Level = level;
    }

    public void Load(string path)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        UseLevel(LevelFile.Load(path));
    }

    public void Save(string path)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        LevelFile.Save(path, Level);
    }

    public void Play()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var next = new Game(Level, platforms => new Box2DPlayerMotion(platforms));
        Stop();
        Game = next;
    }

    public void Advance(double elapsedSeconds, bool left, bool right, bool jumpPressed)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Game?.Advance(elapsedSeconds, left, right, jumpPressed);
    }

    public void Stop()
    {
        Game?.Dispose();
        Game = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        Stop();
        disposed = true;
    }
}
