namespace Platformer.Core;

/// <summary>Resolved position and velocity for one simulation tick in world pixels.</summary>
public readonly record struct PlayerMotionResult(Box Player, float VelocityX, float VelocityY, bool Grounded);

/// <summary>Optional collision provider for a play session. The game owns its lifetime.</summary>
public interface IPlayerMotion : IDisposable
{
    PlayerMotionResult Move(Box player, float velocityX, float velocityY, float seconds);
}
