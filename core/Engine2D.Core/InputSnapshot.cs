using System.Collections.Frozen;

namespace Engine2D.Core;

/// <summary>Held controls and transitions available during one game update.</summary>
public sealed class InputSnapshot
{
    private readonly Dictionary<string, InputActionState2D>? _actions;
    public IReadOnlySet<GameKey2D> KeysDown { get; }
    public IReadOnlySet<GameKey2D> KeysPressed { get; }
    public IReadOnlySet<GameKey2D> KeysReleased { get; }
    public IReadOnlySet<int> VirtualKeysDown { get; }
    public IReadOnlySet<int> VirtualKeysPressed { get; }
    public IReadOnlySet<int> VirtualKeysReleased { get; }
    public PointerSnapshot2D Pointer { get; }

    public InputSnapshot(IEnumerable<GameKey2D>? keysDown = null)
        : this(keysDown, default) { }

    public InputSnapshot(PointerSnapshot2D pointer) : this(null, pointer) { }

    public InputSnapshot(IEnumerable<GameKey2D>? keysDown, PointerSnapshot2D pointer)
        : this(keysDown, pointer, null) { }

    public InputSnapshot(IEnumerable<GameKey2D>? keysDown, PointerSnapshot2D pointer,
        IEnumerable<int>? virtualKeysDown, IEnumerable<int>? virtualKeysPressed = null,
        IEnumerable<int>? virtualKeysReleased = null, IEnumerable<GameKey2D>? keysPressed = null,
        IEnumerable<GameKey2D>? keysReleased = null)
        : this(Freeze(keysDown), Freeze(keysPressed), Freeze(keysReleased), pointer,
            FreezeVirtualKeys(virtualKeysDown), FreezeVirtualKeys(virtualKeysPressed),
            FreezeVirtualKeys(virtualKeysReleased), null) { }

    private InputSnapshot(IReadOnlySet<GameKey2D> keysDown, IReadOnlySet<GameKey2D> keysPressed,
        IReadOnlySet<GameKey2D> keysReleased, PointerSnapshot2D pointer, IReadOnlySet<int> virtualKeysDown,
        IReadOnlySet<int> virtualKeysPressed, IReadOnlySet<int> virtualKeysReleased,
        Dictionary<string, InputActionState2D>? actions)
    {
        KeysDown = keysDown;
        KeysPressed = keysPressed;
        KeysReleased = keysReleased;
        Pointer = pointer;
        VirtualKeysDown = virtualKeysDown;
        VirtualKeysPressed = virtualKeysPressed;
        VirtualKeysReleased = virtualKeysReleased;
        _actions = actions;
    }

    public bool IsDown(GameKey2D key) => KeysDown.Contains(key);
    public bool WasPressed(GameKey2D key) => KeysPressed.Contains(key);
    public bool WasReleased(GameKey2D key) => KeysReleased.Contains(key);
    public bool IsVirtualKeyDown(int key) => VirtualKeysDown.Contains(key);
    public bool WasVirtualKeyPressed(int key) => VirtualKeysPressed.Contains(key);
    public bool WasVirtualKeyReleased(int key) => VirtualKeysReleased.Contains(key);
    public bool IsActionDown(string action) => HasActionState(action, InputActionState2D.Down);
    public bool WasActionPressed(string action) => HasActionState(action, InputActionState2D.Pressed);
    public bool WasActionReleased(string action) => HasActionState(action, InputActionState2D.Released);

    private bool HasActionState(string action, InputActionState2D state) =>
        _actions is not null && _actions.TryGetValue(action, out var value) && (value & state) != 0;

    internal InputSnapshot WithEdges(IEnumerable<GameKey2D> pressed, IEnumerable<GameKey2D> released,
        IEnumerable<int> virtualPressed, IEnumerable<int> virtualReleased, PointerButton2D pointerPressed,
        PointerButton2D pointerReleased, Dictionary<string, InputActionState2D>? actions) =>
        new(KeysDown, Freeze(pressed), Freeze(released),
            Pointer with { ButtonsPressed = pointerPressed, ButtonsReleased = pointerReleased },
            VirtualKeysDown, Freeze(virtualPressed), Freeze(virtualReleased), actions);

    internal InputSnapshot WithoutEdges(Dictionary<string, InputActionState2D>? actions = null) =>
        new(KeysDown, FrozenSet<GameKey2D>.Empty, FrozenSet<GameKey2D>.Empty, Pointer.WithoutEdges(),
            VirtualKeysDown, FrozenSet<int>.Empty, FrozenSet<int>.Empty, actions);

    private static FrozenSet<T> Freeze<T>(IEnumerable<T>? values) =>
        values?.ToFrozenSet() ?? FrozenSet<T>.Empty;

    private static FrozenSet<int> FreezeVirtualKeys(IEnumerable<int>? values)
    {
        FrozenSet<int> keys = Freeze(values);
        foreach (int key in keys)
            if (!InputActionMap2D.IsValidVirtualKey(key))
                throw new ArgumentOutOfRangeException(nameof(values), key, "A virtual-key code must be from 1 through 254.");
        return keys;
    }
}
