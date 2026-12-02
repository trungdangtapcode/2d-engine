using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Platformer.Runtime.Windows;

/// <summary>
/// Owns a top-level Win32 game window and its keyboard state. Create, pump, and dispose
/// this object on the same thread. Rendering surfaces should be disposed before this window.
/// </summary>
public sealed class GameWindow : IDisposable
{
    private const uint WsOverlappedWindow = 0x00CF0000;
    private const uint WsClipChildren = 0x02000000;
    private const int WmNccreate = 0x0081;
    private const int WmClose = 0x0010;
    private const int WmDestroy = 0x0002;
    private const int WmSetFocus = 0x0007;
    private const int WmKillFocus = 0x0008;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const int WmQuit = 0x0012;
    private const int PmRemove = 0x0001;
    private const int SwShow = 5;
    private const int GwlUserData = -21;
    private const int VkEscape = 0x1B;
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkAlt = 0x12;
    private const int VkLeftShift = 0xA0;
    private const int VkLeftControl = 0xA2;
    private const int VkLeftAlt = 0xA4;
    private const int RightShiftScanCode = 0x36;
    private const int ExtendedKeyFlag = 1 << 24;
    private const uint IdcArrow = 32512;

    private static readonly string ClassName =
        $"{typeof(GameWindow).Assembly.GetName().Name}.Platformer.Runtime.Windows.GameWindow.{Environment.ProcessId}";
    private static readonly WindowProcedure WindowProcedureDelegate = WindowProcedureImpl;
    private static readonly Lazy<ushort> RegisteredClass = new(RegisterWindowClass,
        LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly int _ownerThreadId = Environment.CurrentManagedThreadId;
    private readonly bool[] _keysDown = new bool[256];
    private readonly bool[] _keysPressed = new bool[256];
    private readonly bool[] _keysReleased = new bool[256];
    private readonly bool _closeOnEscape;
    private GCHandle _selfHandle;
    private IntPtr _handle;
    private bool _closeRequested;
    private bool _active;
    private bool _disposed;

    /// <summary>Creates an overlapped native window. Width and height are client-area pixels.</summary>
    public GameWindow(string title, int width, int height)
        : this(title, width, height, closeOnEscape: true) { }

    public GameWindow(string title, int width, int height, bool closeOnEscape)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        _closeOnEscape = closeOnEscape;

        _ = RegisteredClass.Value;
        _selfHandle = GCHandle.Alloc(this, GCHandleType.Normal);
        var style = WsOverlappedWindow | WsClipChildren;
        var rectangle = new NativeRect { Left = 0, Top = 0, Right = width, Bottom = height };
        if (!NativeMethods.AdjustWindowRectEx(ref rectangle, style, false, 0))
        {
            _selfHandle.Free();
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not calculate the game window size.");
        }

        var instance = NativeMethods.GetModuleHandleW(null);
        _handle = NativeMethods.CreateWindowExW(0, ClassName, title, style,
            NativeMethods.CwUseDefault, NativeMethods.CwUseDefault,
            rectangle.Right - rectangle.Left, rectangle.Bottom - rectangle.Top,
            IntPtr.Zero, IntPtr.Zero, instance, GCHandle.ToIntPtr(_selfHandle));
        if (_handle == IntPtr.Zero)
        {
            _selfHandle.Free();
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create the game window.");
        }
    }

    /// <summary>The HWND used as parent for the native graphics viewport.</summary>
    public IntPtr Handle => _handle;

    /// <summary>True while the game window owns keyboard focus.</summary>
    public bool IsActive => _active;

    /// <summary>True when the window is minimized.</summary>
    public bool IsMinimized
    {
        get
        {
            ThrowIfDisposed();
            return NativeMethods.IsIconic(_handle);
        }
    }

    /// <summary>Gets the current drawable client area in physical pixels.</summary>
    public (int Width, int Height) ClientSize
    {
        get
        {
            ThrowIfDisposed();
            if (!NativeMethods.GetClientRect(_handle, out var rectangle))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not read the game window client size.");
            return (rectangle.Right - rectangle.Left, rectangle.Bottom - rectangle.Top);
        }
    }

    /// <summary>Displays and activates the window.</summary>
    public void Show()
    {
        VerifyOwnerThread();
        ThrowIfDisposed();
        NativeMethods.ShowWindow(_handle, SwShow);
        // UpdateWindow returns false when no invalidated region needs painting; that is normal.
        NativeMethods.UpdateWindow(_handle);
    }

    /// <summary>Changes the native window title using the Unicode Win32 API.</summary>
    public void SetTitle(string title)
    {
        VerifyOwnerThread();
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(title);
        if (!NativeMethods.SetWindowTextW(_handle, title))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not set the game window title.");
    }

    /// <summary>
    /// Dispatches pending thread messages. Returns false after close or Escape is requested;
    /// the HWND stays alive until Dispose so callers can release child GPU resources first.
    /// </summary>
    public bool PumpEvents()
    {
        VerifyOwnerThread();
        ThrowIfDisposed();
        while (NativeMethods.PeekMessageW(out var message, IntPtr.Zero, 0, 0, PmRemove))
        {
            if (message.Id == WmQuit)
            {
                _closeRequested = true;
                break;
            }
            NativeMethods.TranslateMessage(in message);
            NativeMethods.DispatchMessageW(in message);
        }
        return !_closeRequested;
    }

    /// <summary>Checks a Win32 virtual-key code, such as 0x41 for A or 0x20 for Space.</summary>
    public bool IsDown(int virtualKey)
    {
        if ((uint)virtualKey >= (uint)_keysDown.Length)
            throw new ArgumentOutOfRangeException(nameof(virtualKey), "A virtual-key code must be from 0 through 255.");
        return _active && _keysDown[virtualKey];
    }

    internal ReadOnlySpan<bool> KeyStates => _keysDown;
    internal ReadOnlySpan<bool> PressedKeys => _keysPressed;
    internal ReadOnlySpan<bool> ReleasedKeys => _keysReleased;

    internal void ClearKeyTransitions()
    {
        Array.Clear(_keysPressed);
        Array.Clear(_keysReleased);
    }

    public void Dispose()
    {
        if (_disposed) return;
        VerifyOwnerThread();

        // The caller owns renderer/child-window lifetime. Leave the parent HWND valid until
        // this point so those resources can be torn down before DestroyWindow.
        if (_handle != IntPtr.Zero && NativeMethods.IsWindow(_handle))
        {
            if (!NativeMethods.DestroyWindow(_handle))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not destroy the game window.");
        }
        _handle = IntPtr.Zero;
        Array.Clear(_keysDown);
        ClearKeyTransitions();
        _active = false;
        _disposed = true;
        if (_selfHandle.IsAllocated) _selfHandle.Free();
        GC.SuppressFinalize(this);
    }

    private void OnMessage(int message, IntPtr wParam, IntPtr lParam)
    {
        switch (message)
        {
            case WmClose:
                _closeRequested = true;
                break;
            case WmDestroy:
                _closeRequested = true;
                break;
            case WmSetFocus:
                _active = true;
                break;
            case WmKillFocus:
                _active = false;
                Array.Clear(_keysDown);
                ClearKeyTransitions();
                break;
            case WmKeyDown:
            case WmSysKeyDown:
                var downKey = unchecked((int)wParam.ToInt64());
                UpdateKey(downKey, lParam, isDown: true);
                if (_closeOnEscape && downKey == VkEscape) _closeRequested = true;
                break;
            case WmKeyUp:
            case WmSysKeyUp:
                var upKey = unchecked((int)wParam.ToInt64());
                UpdateKey(upKey, lParam, isDown: false);
                break;
        }
    }

    private void UpdateKey(int key, IntPtr lParam, bool isDown)
    {
        if (!_active || key is < 1 or > 254) return;

        // Win32 reports generic modifier codes in key messages. The message flags identify the side.
        int flags = unchecked((int)lParam.ToInt64());
        bool isExtended = (flags & ExtendedKeyFlag) != 0;
        switch (key)
        {
            case VkShift:
                int scanCode = (flags >> 16) & 0xFF;
                UpdateModifier(key, VkLeftShift, scanCode == RightShiftScanCode, isDown);
                break;
            case VkControl:
                UpdateModifier(key, VkLeftControl, isExtended, isDown);
                break;
            case VkAlt:
                UpdateModifier(key, VkLeftAlt, isExtended, isDown);
                break;
            default:
                SetKeyState(key, isDown);
                break;
        }
    }

    private void UpdateModifier(int genericKey, int leftKey, bool isRight, bool isDown)
    {
        int rightKey = leftKey + 1;
        SetKeyState(isRight ? rightKey : leftKey, isDown);
        SetKeyState(genericKey, _keysDown[leftKey] || _keysDown[rightKey]);
    }

    private void SetKeyState(int key, bool isDown)
    {
        if (_keysDown[key] == isDown) return;
        _keysDown[key] = isDown;
        if (isDown)
            _keysPressed[key] = true;
        else
            _keysReleased[key] = true;
    }

    private void VerifyOwnerThread()
    {
        if (Environment.CurrentManagedThreadId != _ownerThreadId)
            throw new InvalidOperationException("GameWindow must be shown, pumped, and disposed on its creating thread.");
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private static ushort RegisterWindowClass()
    {
        var windowClass = new WindowClassEx
        {
            Size = (uint)Marshal.SizeOf<WindowClassEx>(),
            Style = 0,
            WindowProcedure = Marshal.GetFunctionPointerForDelegate(WindowProcedureDelegate),
            Instance = NativeMethods.GetModuleHandleW(null),
            Cursor = NativeMethods.LoadCursorW(IntPtr.Zero, new IntPtr(IdcArrow)),
            ClassName = ClassName
        };
        var atom = NativeMethods.RegisterClassExW(in windowClass);
        if (atom == 0) throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not register the game window class.");
        return atom;
    }

    private static IntPtr WindowProcedureImpl(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (message == WmNccreate)
            {
                var create = Marshal.PtrToStructure<CreateStruct>(lParam);
                var self = GCHandle.FromIntPtr(create.CreateParameters).Target as GameWindow;
                if (self is null) return IntPtr.Zero;
                NativeMethods.SetUserData(hwnd, GwlUserData, create.CreateParameters);
            }

            var handle = NativeMethods.GetUserData(hwnd, GwlUserData);
            if (handle != IntPtr.Zero && GCHandle.FromIntPtr(handle).Target is GameWindow owner)
            {
                owner.OnMessage(unchecked((int)message), wParam, lParam);
                if (message == WmClose) return IntPtr.Zero;
                if (message == WmNccreate) return new IntPtr(1);
            }
        }
        catch
        {
            // Managed exceptions must never unwind through the unmanaged window procedure.
            return IntPtr.Zero;
        }
        return NativeMethods.DefWindowProcW(hwnd, message, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClassEx
    {
        public uint Size;
        public uint Style;
        public IntPtr WindowProcedure;
        public int ClassExtra;
        public int WindowExtra;
        public IntPtr Instance;
        public IntPtr Icon;
        public IntPtr Cursor;
        public IntPtr Background;
        [MarshalAs(UnmanagedType.LPWStr)] public string? MenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string? ClassName;
        public IntPtr SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Win32Message
    {
        public IntPtr Window;
        public uint Id;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public NativePoint Point;
        public uint Private;
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct CreateStruct
    {
        public IntPtr CreateParameters;
        public IntPtr Instance;
        public IntPtr Menu;
        public IntPtr Parent;
        public int Height, Width, Y, X;
        public int Style;
        public IntPtr Name;
        public IntPtr Class;
        public uint ExtendedStyle;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr WindowProcedure(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    private static class NativeMethods
    {
        internal const int CwUseDefault = unchecked((int)0x80000000);

        [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern IntPtr GetModuleHandleW(string? moduleName);

        [DllImport("user32.dll", EntryPoint = "RegisterClassExW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        internal static extern ushort RegisterClassExW(in WindowClassEx windowClass);

        [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        internal static extern IntPtr CreateWindowExW(uint exStyle, string className, string title, uint style,
            int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

        [DllImport("user32.dll", EntryPoint = "DefWindowProcW", ExactSpelling = true)]
        internal static extern IntPtr DefWindowProcW(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", EntryPoint = "AdjustWindowRectEx", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool AdjustWindowRectEx(ref NativeRect rectangle, uint style, [MarshalAs(UnmanagedType.Bool)] bool menu, uint exStyle);

        [DllImport("user32.dll", EntryPoint = "LoadCursorW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern IntPtr LoadCursorW(IntPtr instance, IntPtr cursorName);

        [DllImport("user32.dll", EntryPoint = "ShowWindow", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool ShowWindow(IntPtr hwnd, int command);

        [DllImport("user32.dll", EntryPoint = "UpdateWindow", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UpdateWindow(IntPtr hwnd);

        [DllImport("user32.dll", EntryPoint = "GetClientRect", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetClientRect(IntPtr hwnd, out NativeRect rectangle);

        [DllImport("user32.dll", EntryPoint = "IsIconic", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsIconic(IntPtr hwnd);

        [DllImport("user32.dll", EntryPoint = "SetWindowTextW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetWindowTextW(IntPtr hwnd, string title);

        [DllImport("user32.dll", EntryPoint = "PeekMessageW", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PeekMessageW(out Win32Message message, IntPtr hwnd, uint minFilter, uint maxFilter, uint remove);

        [DllImport("user32.dll", EntryPoint = "TranslateMessage", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool TranslateMessage(in Win32Message message);

        [DllImport("user32.dll", EntryPoint = "DispatchMessageW", ExactSpelling = true)]
        internal static extern IntPtr DispatchMessageW(in Win32Message message);

        [DllImport("user32.dll", EntryPoint = "DestroyWindow", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool DestroyWindow(IntPtr hwnd);

        [DllImport("user32.dll", EntryPoint = "IsWindow", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindow(IntPtr hwnd);

        internal static void SetUserData(IntPtr hwnd, int index, IntPtr value)
        {
            if (IntPtr.Size == 8) SetWindowLongPtrW(hwnd, index, value);
            else SetWindowLongW(hwnd, index, value.ToInt32());
        }

        internal static IntPtr GetUserData(IntPtr hwnd, int index) =>
            IntPtr.Size == 8 ? GetWindowLongPtrW(hwnd, index) : new IntPtr(GetWindowLongW(hwnd, index));

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", ExactSpelling = true, SetLastError = true)]
        internal static extern IntPtr SetWindowLongPtrW(IntPtr hwnd, int index, IntPtr value);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", ExactSpelling = true, SetLastError = true)]
        internal static extern IntPtr GetWindowLongPtrW(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW", ExactSpelling = true, SetLastError = true)]
        internal static extern int SetWindowLongW(IntPtr hwnd, int index, int value);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW", ExactSpelling = true, SetLastError = true)]
        internal static extern int GetWindowLongW(IntPtr hwnd, int index);
    }
}
