using System.ComponentModel;
using System.Runtime.InteropServices;
using Veldrid;
using Veldrid.OpenGL;

namespace Platformer.Graphics;

/// <summary>
/// A GPU viewport child window for a WinForms Panel (or any native parent HWND).
/// Construct and use it on the UI thread. The viewport owns its child HWND and renderer.
/// </summary>
public sealed class GraphicsViewport : IDisposable
{
    private readonly RendererBackend _backend;
    private readonly WglContextOwner? _wgl;
    private readonly VeldridSpriteRenderer _renderer;
    private readonly int _ownerThread = Environment.CurrentManagedThreadId;
    private bool _pointerCaptureEnabled;
    private int _capturedPointerButtons;
    private bool _disposed;

    public GraphicsViewport(IntPtr parentHwnd, RendererBackend backend, int width, int height)
    {
        if (parentHwnd == IntPtr.Zero || !Native.IsWindow(parentHwnd))
            throw new ArgumentException("A valid parent HWND is required. Pass the handle of a WinForms Panel.", nameof(parentHwnd));
        if (backend is not (RendererBackend.Direct3D11 or RendererBackend.OpenGL))
            throw new ArgumentOutOfRangeException(nameof(backend));
        _backend = backend;
        WindowClass.EnsureRegistered();
        ChildHwnd = Native.CreateWindowEx(0, WindowClass.Name, string.Empty,
            Native.WsChild | Native.WsVisible | Native.WsClipSiblings | Native.WsClipChildren,
            0, 0, Math.Max(width, 1), Math.Max(height, 1), parentHwnd,
            IntPtr.Zero, Native.GetModuleHandle(null), IntPtr.Zero);
        if (ChildHwnd == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create GPU viewport child window.");
        GraphicsDevice? device = null;
        WglContextOwner? wgl = null;
        VeldridSpriteRenderer? renderer = null;
        try
        {
            WindowClass.SetOwner(ChildHwnd, this);
            var options = new GraphicsDeviceOptions(debug: false, swapchainDepthFormat: null, syncToVerticalBlank: false);
            if (backend == RendererBackend.Direct3D11)
                device = GraphicsDevice.CreateD3D11(options, ChildHwnd, (uint)Math.Max(width, 1), (uint)Math.Max(height, 1));
            else
            {
                wgl = WglContextOwner.Create(ChildHwnd);
                wgl.MakeCurrentForDeviceInitialization();
                var platform = new OpenGLPlatformInfo(wgl.Context, wgl.GetProcAddress, wgl.MakeCurrent,
                    () => wgl.CurrentContext, wgl.ClearCurrent, wgl.DeleteContext, wgl.SwapBuffers, wgl.SetSyncToVerticalBlank);
                device = GraphicsDevice.CreateOpenGL(options, platform, (uint)Math.Max(width, 1), (uint)Math.Max(height, 1));
            }
            GraphicsDevice ownedDevice = device;
            device = null; // The renderer constructor owns and disposes the device, including construction failures.
            renderer = new VeldridSpriteRenderer(ownedDevice, Math.Max(width, 1), Math.Max(height, 1));
            TextureHandle whiteTexture = renderer.CreateTexture(TextureData.White);
            _renderer = renderer; renderer = null;
            _wgl = wgl; wgl = null;
            WhiteTexture = whiteTexture;
        }
        catch
        {
            try { renderer?.Dispose(); device?.Dispose(); }
            finally
            {
                try { wgl?.Dispose(); }
                finally { Native.DestroyWindow(ChildHwnd); }
            }
            throw;
        }
    }

    public IntPtr ChildHwnd { get; private set; }
    public RendererBackend Backend => _backend;
    public string Name => _renderer.Name;
    public string DeviceDescription => _renderer.DeviceDescription;
    public int Width => _renderer.Width;
    public int Height => _renderer.Height;
    public TextureHandle WhiteTexture { get; private set; }
    public System.Numerics.Vector4 ClearColor { get => _renderer.ClearColor; set => _renderer.ClearColor = value; }

    /// <summary>Raised when the user presses a mouse button in the viewport; coordinates are client pixels.</summary>
    public event EventHandler<ViewportPointerEventArgs>? PointerDown;

    /// <summary>Raised for pointer button transitions when opt-in pointer capture is enabled.</summary>
    public event EventHandler<ViewportPointerButtonEventArgs>? PointerButtonChanged;

    /// <summary>
    /// Enables native mouse capture for clients that need button release messages after the
    /// pointer leaves this child window. Existing viewport clients do not capture by default.
    /// </summary>
    public void EnablePointerCapture(bool enabled = true)
    {
        ThrowIfDisposed();
        _pointerCaptureEnabled = enabled;
        if (!enabled) ReleasePointerCapture();
    }

    /// <summary>Releases any capture owned by this viewport without changing the opt-in setting.</summary>
    public void ReleasePointerCapture()
    {
        ThrowIfDisposed();
        CancelCapturedButtons();
        if (Native.GetCapture() != ChildHwnd) return;
        Native.ReleaseCapture();
    }

    public TextureHandle CreateTexture(TextureData data) { ThrowIfDisposed(); return _renderer.CreateTexture(data); }
    public void DestroyTexture(TextureHandle texture) { ThrowIfDisposed(); _renderer.DestroyTexture(texture); }

    /// <summary>Call with Panel.ClientSize in physical pixels from its Resize event.</summary>
    public void Resize(int pixelWidth, int pixelHeight)
    {
        ThrowIfDisposed();
        if (pixelWidth <= 0 || pixelHeight <= 0) return;
        if (!Native.SetWindowPos(ChildHwnd, IntPtr.Zero, 0, 0, pixelWidth, pixelHeight,
            Native.SwpNoZOrder | Native.SwpNoActivate | Native.SwpNoOwnerZOrder))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not resize the GPU viewport.");
        _renderer.Resize(pixelWidth, pixelHeight);
    }

    /// <summary>Draws sprites in array order and presents one frame.</summary>
    public void Render(in Camera2D camera, ReadOnlySpan<SpriteDraw> sprites)
    {
        ThrowIfDisposed(); _renderer.Render(camera, sprites);
    }

    public void Dispose()
    {
        if (_disposed) return;
        VerifyOwnerThread();
        _pointerCaptureEnabled = false;
        CancelCapturedButtons();
        if (Native.GetCapture() == ChildHwnd) Native.ReleaseCapture();
        _disposed = true;
        try { _renderer.Dispose(); }
        finally
        {
            try { _wgl?.Dispose(); }
            finally
            {
                if (ChildHwnd != IntPtr.Zero) Native.DestroyWindow(ChildHwnd);
                ChildHwnd = IntPtr.Zero;
            }
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        VerifyOwnerThread();
    }

    private void VerifyOwnerThread()
    {
        if (Environment.CurrentManagedThreadId != _ownerThread)
            throw new InvalidOperationException("Use the graphics viewport on its creating thread.");
    }

    private void OnPointerButton(int x, int y, int button, bool isDown)
    {
        int mask = 1 << (button - 1);
        if (isDown)
        {
            if ((_capturedPointerButtons & mask) != 0) return;
            _capturedPointerButtons |= mask;
            if (Native.GetCapture() != ChildHwnd) Native.SetCapture(ChildHwnd);
        }
        else
        {
            if ((_capturedPointerButtons & mask) == 0) return;
            _capturedPointerButtons &= ~mask;
        }
        try { PointerButtonChanged?.Invoke(this, new(x, y, button, isDown)); }
        catch { /* Managed event exceptions must not cross the native WndProc boundary. */ }
    }

    private void CancelCapturedButtons()
    {
        int buttons = _capturedPointerButtons;
        _capturedPointerButtons = 0;
        for (int button = 1; button <= 3; button++)
        {
            if ((buttons & (1 << (button - 1))) == 0) continue;
            try { PointerButtonChanged?.Invoke(this, new(0, 0, button, isDown: false)); }
            catch { /* Managed event exceptions must not cross the native WndProc boundary. */ }
        }
    }

    private static class WindowClass
    {
        internal const string Name = "Platformer.Graphics.Viewport.v1";
        private const uint CsOwnDc = 0x0020;
        private static readonly Native.WindowProc Procedure = WndProc;
        private static readonly Dictionary<IntPtr, WeakReference<GraphicsViewport>> Owners = new();
        private static readonly object Gate = new();
        private static bool _registered;

        internal static void EnsureRegistered()
        {
            lock (Gate)
            {
                if (_registered) return;
                var wc = new Native.WndClassEx { Size = (uint)Marshal.SizeOf<Native.WndClassEx>(), Style = CsOwnDc,
                    Procedure = Marshal.GetFunctionPointerForDelegate(Procedure), Instance = Native.GetModuleHandle(null),
                    ClassName = Name };
                if (Native.RegisterClassEx(ref wc) == 0 && Marshal.GetLastWin32Error() != 1410)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not register viewport window class.");
                _registered = true;
            }
        }

        internal static void SetOwner(IntPtr hwnd, GraphicsViewport owner)
        {
            lock (Gate) Owners[hwnd] = new(owner);
        }

        private static IntPtr WndProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
        {
            GraphicsViewport? owner = null;
            lock (Gate)
                if (Owners.TryGetValue(hwnd, out WeakReference<GraphicsViewport>? weak)) weak.TryGetTarget(out owner);
            if (message == Native.WmMouseActivate)
                return new IntPtr(owner?._pointerCaptureEnabled == true ? Native.MaActivate : Native.MaNoActivate);
            if (owner is not null && message is Native.WmLButtonDown or Native.WmRButtonDown or Native.WmMButtonDown)
            {
                if (owner._pointerCaptureEnabled) Native.SetFocus(Native.GetParent(hwnd));
                long packed = lParam.ToInt64();
                int x = unchecked((short)(packed & 0xFFFF));
                int y = unchecked((short)((packed >> 16) & 0xFFFF));
                int button = message == Native.WmLButtonDown ? 1 : message == Native.WmRButtonDown ? 2 : 3;
                try { owner.PointerDown?.Invoke(owner, new(x, y, button)); }
                catch { /* Managed event exceptions must not cross the native WndProc boundary. */ }
                if (owner._pointerCaptureEnabled) owner.OnPointerButton(x, y, button, isDown: true);
            }
            else if (owner is not null && message is Native.WmLButtonUp or Native.WmRButtonUp or Native.WmMButtonUp)
            {
                long packed = lParam.ToInt64();
                int x = unchecked((short)(packed & 0xFFFF));
                int y = unchecked((short)((packed >> 16) & 0xFFFF));
                int button = message == Native.WmLButtonUp ? 1 : message == Native.WmRButtonUp ? 2 : 3;
                if (owner._pointerCaptureEnabled)
                {
                    owner.OnPointerButton(x, y, button, isDown: false);
                    if (owner._capturedPointerButtons == 0) owner.ReleasePointerCapture();
                }
            }
            else if (owner is not null && owner._pointerCaptureEnabled && message == Native.WmCancelMode)
            {
                owner.CancelCapturedButtons();
                if (Native.GetCapture() == hwnd) Native.ReleaseCapture();
            }
            else if (owner is not null && owner._pointerCaptureEnabled && message == Native.WmCaptureChanged)
            {
                owner.CancelCapturedButtons();
            }
            if (message == Native.WmNcDestroy)
            {
                lock (Gate) Owners.Remove(hwnd);
                if (owner is not null) owner.ChildHwnd = IntPtr.Zero;
            }
            return Native.DefWindowProc(hwnd, message, wParam, lParam);
        }

    }

    private static class Native
    {
        internal const int WsChild = unchecked((int)0x40000000);
        internal const int WsVisible = 0x10000000;
        internal const int WsClipSiblings = 0x04000000;
        internal const int WsClipChildren = 0x02000000;
        internal const uint SwpNoZOrder = 0x0004, SwpNoActivate = 0x0010, SwpNoOwnerZOrder = 0x0200;
        internal const uint WmLButtonDown = 0x0201, WmLButtonUp = 0x0202;
        internal const uint WmRButtonDown = 0x0204, WmRButtonUp = 0x0205;
        internal const uint WmMButtonDown = 0x0207, WmMButtonUp = 0x0208;
        internal const uint WmCancelMode = 0x001F, WmCaptureChanged = 0x0215;
        internal const uint WmMouseActivate = 0x0021, WmNcDestroy = 0x0082;
        internal const int MaActivate = 1, MaNoActivate = 3;

        [UnmanagedFunctionPointer(CallingConvention.Winapi)] internal delegate IntPtr WindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] internal struct WndClassEx
        {
            public uint Size, Style;
            public IntPtr Procedure;
            public int ClassExtra, WindowExtra;
            public IntPtr Instance, Icon, Cursor, Background;
            public string? MenuName, ClassName;
            public IntPtr SmallIcon;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] internal static extern ushort RegisterClassEx(ref WndClassEx wc);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] internal static extern IntPtr CreateWindowEx(int exStyle, string className, string title, int style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool DestroyWindow(IntPtr hwnd);
        [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] internal static extern IntPtr SetCapture(IntPtr hwnd);
        [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool ReleaseCapture();
        [DllImport("user32.dll")] internal static extern IntPtr GetCapture();
        [DllImport("user32.dll")] internal static extern IntPtr GetParent(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern IntPtr SetFocus(IntPtr hwnd);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool IsWindow(IntPtr hwnd);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr GetModuleHandle(string? moduleName);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr DefWindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    }
}

public sealed class ViewportPointerEventArgs(int x, int y, int button) : EventArgs
{
    public int X { get; } = x;
    public int Y { get; } = y;
    /// <summary>1 left, 2 right, 3 middle.</summary>
    public int Button { get; } = button;
}

/// <summary>One native pointer button transition in viewport client pixels.</summary>
public sealed class ViewportPointerButtonEventArgs(int x, int y, int button, bool isDown) : EventArgs
{
    public int X { get; } = x;
    public int Y { get; } = y;
    /// <summary>1 left, 2 right, 3 middle.</summary>
    public int Button { get; } = button;
    public bool IsDown { get; } = isDown;
}
