using System.Numerics;
using System.Runtime.InteropServices;
using Engine2D.Core;
using Platformer.Graphics;
using Platformer.Runtime.Windows;
using GraphicsCamera2D = Platformer.Graphics.Camera2D;

namespace Engine2D.Runtime;

/// <summary>Collects child-HWND mouse messages and maps them into the active Engine2D camera.</summary>
internal sealed class PointerInputCollector2D : IDisposable
{
    private readonly GameWindow _window;
    private readonly GraphicsViewport _viewport;
    private PointerButton2D _buttonsDown;
    private PointerButton2D _pressed;
    private PointerButton2D _released;
    private bool _disposed;

    public PointerInputCollector2D(GameWindow window, GraphicsViewport viewport)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _viewport = viewport ?? throw new ArgumentNullException(nameof(viewport));
        _viewport.PointerButtonChanged += OnPointerButtonChanged;
        _viewport.EnablePointerCapture();
    }

    /// <summary>Begins an input frame. Call before pumping native messages.</summary>
    public void BeginFrame()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _pressed = PointerButton2D.None;
        _released = PointerButton2D.None;
    }

    /// <summary>
    /// Samples the latest pointer position and maps it through the same camera transform used
    /// by GraphicsViewport. Button edges come from actual child-window down/up messages.
    /// </summary>
    public PointerSnapshot2D Capture(in GraphicsCamera2D camera)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        bool active = _window.IsActive && !_window.IsMinimized &&
            Native.GetForegroundWindow() == _window.Handle && _viewport.ChildHwnd != IntPtr.Zero;

        if (!active)
        {
            _viewport.ReleasePointerCapture();
            ReleaseAllButtons();
            _pressed = PointerButton2D.None;
            return new(ButtonsDown: PointerButton2D.None,
                ButtonsReleased: _released);
        }

        if (!Native.GetCursorPos(out Native.NativePoint screen))
            return new(ButtonsDown: _buttonsDown, ButtonsPressed: _pressed, ButtonsReleased: _released);
        Native.NativePoint client = screen;
        if (!Native.ScreenToClient(_viewport.ChildHwnd, ref client))
            return new(ButtonsDown: _buttonsDown, ButtonsPressed: _pressed, ButtonsReleased: _released);
        Vector2 position = new(client.X, client.Y);

        bool inBounds = position.X >= 0 && position.Y >= 0 &&
            position.X < _viewport.Width && position.Y < _viewport.Height;
        if (inBounds && Native.WindowFromPoint(screen) != _viewport.ChildHwnd) inBounds = false;

        if (!inBounds)
            return new(ButtonsDown: _buttonsDown, ButtonsPressed: _pressed, ButtonsReleased: _released);

        Vector2 worldPosition = camera.ScreenToWorld(position, _viewport.Width, _viewport.Height);
        return new(position, worldPosition, _buttonsDown, _pressed, _released);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _viewport.PointerButtonChanged -= OnPointerButtonChanged;
        _viewport.EnablePointerCapture(false);
        _buttonsDown = PointerButton2D.None;
    }

    private void OnPointerButtonChanged(object? sender, ViewportPointerButtonEventArgs args)
    {
        PointerButton2D button = args.Button switch
        {
            1 => PointerButton2D.Left,
            2 => PointerButton2D.Right,
            3 => PointerButton2D.Middle,
            _ => PointerButton2D.None
        };
        if (button == PointerButton2D.None) return;

        if (args.IsDown)
        {
            if ((_buttonsDown & button) == 0) _pressed |= button;
            _buttonsDown |= button;
        }
        else
        {
            if ((_buttonsDown & button) != 0) _released |= button;
            _buttonsDown &= ~button;
        }
    }

    private void ReleaseAllButtons()
    {
        _released |= _buttonsDown;
        _buttonsDown = PointerButton2D.None;
    }

    private static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct NativePoint { public int X, Y; }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetCursorPos(out NativePoint point);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool ScreenToClient(IntPtr hwnd, ref NativePoint point);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        internal static extern IntPtr WindowFromPoint(NativePoint point);
    }
}
