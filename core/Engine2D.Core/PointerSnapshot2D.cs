using System.Numerics;

namespace Engine2D.Core;

[Flags]
public enum PointerButton2D
{
    None = 0,
    Left = 1,
    Right = 2,
    Middle = 4
}

/// <summary>
/// Pointer state for a game update. Positions are available inside the active viewport.
/// WorldPosition is in the current scene's coordinate space, including camera pan and zoom.
/// Edges can be reported without a position, such as a release after leaving the viewport.
/// </summary>
public readonly record struct PointerSnapshot2D(
    Vector2? ViewportPosition = null,
    Vector2? WorldPosition = null,
    PointerButton2D ButtonsDown = PointerButton2D.None,
    PointerButton2D ButtonsPressed = PointerButton2D.None,
    PointerButton2D ButtonsReleased = PointerButton2D.None)
{
    public bool IsInsideViewport => WorldPosition.HasValue;

    public bool IsDown(PointerButton2D button) => Includes(ButtonsDown, button);
    public bool WasPressed(PointerButton2D button) => Includes(ButtonsPressed, button);
    public bool WasReleased(PointerButton2D button) => Includes(ButtonsReleased, button);

    internal PointerSnapshot2D WithoutEdges() => this with
    {
        ButtonsPressed = PointerButton2D.None,
        ButtonsReleased = PointerButton2D.None
    };

    private static bool Includes(PointerButton2D state, PointerButton2D buttons) =>
        buttons != PointerButton2D.None && (state & buttons) == buttons;
}
