namespace Engine2D.Core;

/// <summary>Alternative controls for one named action.</summary>
public sealed record InputActionBinding2D
{
    public IReadOnlyList<GameKey2D> Keys { get; init; } = [];
    public IReadOnlyList<int> VirtualKeys { get; init; } = [];
    public IReadOnlyList<PointerButton2D> PointerButtons { get; init; } = [];
}

/// <summary>Project-defined action names and their keyboard or pointer bindings.</summary>
public sealed class InputActionMap2D
{
    internal static InputActionMap2D Empty { get; } = new(new Dictionary<string, InputActionBinding2D>());
    internal Binding[] Bindings { get; }

    public InputActionMap2D(IReadOnlyDictionary<string, InputActionBinding2D> bindings)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        Bindings = bindings.Select(pair => ValidateBinding(pair.Key, pair.Value)).ToArray();
    }

    private InputActionMap2D(Binding[] bindings) => Bindings = bindings;

    internal InputActionMap2D WithBinding(string name, InputActionBinding2D controls)
    {
        Binding replacement = ValidateBinding(name, controls);
        int index = Array.FindIndex(Bindings, binding => binding.Name == name);
        if (index < 0) return new InputActionMap2D([.. Bindings, replacement]);

        Binding[] updated = (Binding[])Bindings.Clone();
        updated[index] = replacement;
        return new InputActionMap2D(updated);
    }

    private static Binding ValidateBinding(string name, InputActionBinding2D controls)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim() != name)
            throw new ArgumentException("Action names must be nonempty and have no leading or trailing spaces.", nameof(name));
        if (controls?.Keys is null || controls.VirtualKeys is null || controls.PointerButtons is null ||
            (controls.Keys.Count == 0 && controls.VirtualKeys.Count == 0 && controls.PointerButtons.Count == 0))
            throw new ArgumentException($"Action '{name}' needs at least one key or pointer button.", nameof(controls));
        if (controls.Keys.Any(key => !Enum.IsDefined(key)))
            throw new ArgumentException($"Action '{name}' has an unknown key.", nameof(controls));
        if (controls.VirtualKeys.Any(key => !IsValidVirtualKey(key)))
            throw new ArgumentException($"Action '{name}' has a virtual-key code outside 1 through 254.", nameof(controls));

        PointerButton2D pointerButtons = PointerButton2D.None;
        foreach (PointerButton2D button in controls.PointerButtons)
        {
            if (button is not (PointerButton2D.Left or PointerButton2D.Right or PointerButton2D.Middle))
                throw new ArgumentException($"Action '{name}' has an invalid pointer button.", nameof(controls));
            pointerButtons |= button;
        }
        return new Binding(name, controls.Keys.Distinct().ToArray(), controls.VirtualKeys.Distinct().ToArray(), pointerButtons);
    }

    internal static bool IsValidVirtualKey(int key) => key is >= 1 and <= 254;

    internal sealed record Binding(string Name, GameKey2D[] Keys, int[] VirtualKeys, PointerButton2D PointerButtons);
}

[Flags]
internal enum InputActionState2D { None = 0, Down = 1, Pressed = 2, Released = 4 }

internal sealed class InputActionTracker2D(InputActionMap2D map)
{
    private readonly InputActionState2D[] _states = new InputActionState2D[map.Bindings.Length];

    public InputActionTracker2D Rebind(string name, InputActionBinding2D controls, InputSnapshot input)
    {
        InputActionMap2D replacement = map.WithBinding(name, controls);
        var tracker = new InputActionTracker2D(replacement);
        int index = Array.FindIndex(replacement.Bindings, binding => binding.Name == name);
        _states.CopyTo(tracker._states, 0);
        tracker._states[index] = IsDown(replacement.Bindings[index], input) ? InputActionState2D.Down : InputActionState2D.None;
        return tracker;
    }

    public void Observe(InputSnapshot input)
    {
        PointerSnapshot2D pointer = input.Pointer;
        for (int i = 0; i < _states.Length; i++)
        {
            InputActionMap2D.Binding binding = map.Bindings[i];
            InputActionState2D prior = _states[i];
            bool wasDown = (prior & InputActionState2D.Down) != 0;
            bool isDown = IsDown(binding, input);
            InputActionState2D current = isDown ? prior | InputActionState2D.Down : prior & ~InputActionState2D.Down;
            if (!wasDown && isDown) current |= InputActionState2D.Pressed;
            if (wasDown && !isDown) current |= InputActionState2D.Released;

            // Both transitions of a tap can arrive between two samples of the held state.
            if (!wasDown && !isDown &&
                ((binding.PointerButtons & pointer.ButtonsPressed & pointer.ButtonsReleased) != 0 ||
                 binding.Keys.Any(key => input.WasPressed(key) && input.WasReleased(key)) ||
                 binding.VirtualKeys.Any(key => input.WasVirtualKeyPressed(key) && input.WasVirtualKeyReleased(key))))
                current |= InputActionState2D.Pressed | InputActionState2D.Released;
            _states[i] = current;
        }
    }

    private static bool IsDown(InputActionMap2D.Binding binding, InputSnapshot input) =>
        binding.Keys.Any(input.IsDown) || binding.VirtualKeys.Any(input.IsVirtualKeyDown) ||
        (binding.PointerButtons & input.Pointer.ButtonsDown) != 0;

    public Dictionary<string, InputActionState2D>? Snapshot()
    {
        if (_states.Length == 0) return null;
        var snapshot = new Dictionary<string, InputActionState2D>(_states.Length, StringComparer.Ordinal);
        for (int i = 0; i < _states.Length; i++)
            if (_states[i] != InputActionState2D.None)
                snapshot.Add(map.Bindings[i].Name, _states[i]);
        return snapshot;
    }

    public void ClearEdges()
    {
        for (int i = 0; i < _states.Length; i++)
            _states[i] &= InputActionState2D.Down;
    }

    public void Reset() => Array.Clear(_states);
}
