using Platformer.Core;

namespace Platformer.Runtime;

/// <summary>Normalized per-frame controls supplied to a game script.</summary>
public readonly record struct PlayerInput(bool Left, bool Right, bool JumpPressed);

/// <summary>Lets a game modify input before the runtime advances the simulation.</summary>
public interface IGameScript
{
    PlayerInput ReadInput(PlayerInput input, Game game);
}

/// <summary>Uses the controls provided by the player without modification.</summary>
public sealed class DefaultGameScript : IGameScript
{
    public static DefaultGameScript Instance { get; } = new();

    private DefaultGameScript() { }

    public PlayerInput ReadInput(PlayerInput input, Game game) => input;
}
