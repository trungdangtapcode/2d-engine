using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Platformer.Graphics;

/// <summary>Owns an OpenGL 3.3 WGL context for the private CS_OWNDC viewport window.</summary>
internal sealed class WglContextOwner : IDisposable
{
    private const uint PfdDrawToWindow = 0x00000004, PfdSupportOpenGL = 0x00000020, PfdDoubleBuffer = 0x00000001;
    private static readonly IntPtr OpenGlLibrary = NativeLibrary.Load("opengl32.dll");
    private bool _contextDeleted, _disposed;

    private WglContextOwner(IntPtr dc, IntPtr context)
    {
        DeviceContext = dc;
        Context = context;
    }
    public IntPtr DeviceContext { get; }
    public IntPtr Context { get; }

    public static WglContextOwner Create(IntPtr window)
    {
        IntPtr dc = Wgl.GetDC(window);
        if (dc == IntPtr.Zero) throw Error("GetDC failed.");
        IntPtr legacy = IntPtr.Zero, modern = IntPtr.Zero;
        try
        {
            var descriptor = PixelFormatDescriptor.Create();
            int format = Wgl.ChoosePixelFormat(dc, in descriptor);
            if (format == 0 || !Wgl.SetPixelFormat(dc, format, in descriptor)) throw Error("Could not set the viewport OpenGL pixel format.");
            legacy = Wgl.CreateContext(dc);
            if (legacy == IntPtr.Zero || !Wgl.MakeCurrent(dc, legacy)) throw Error("Could not create a WGL bootstrap context.");
            IntPtr address = Wgl.GetProcAddress("wglCreateContextAttribsARB");
            if (InvalidProc(address)) throw new NotSupportedException("The OpenGL driver lacks WGL_ARB_create_context.");
            var create = Marshal.GetDelegateForFunctionPointer<CreateContextAttribs>(address);
            modern = create(dc, IntPtr.Zero, [0x2091, 3, 0x2092, 3, 0x9126, 0x00000001, 0x2094, 0, 0]);
            if (modern == IntPtr.Zero) throw Error("The OpenGL driver could not create an OpenGL 3.3 core context.");
            if (!Wgl.MakeCurrent(IntPtr.Zero, IntPtr.Zero)) throw Error("Could not release the bootstrap WGL context.");
            Wgl.DeleteContext(legacy); legacy = IntPtr.Zero;
            return new(dc, modern);
        }
        catch
        {
            if (Wgl.GetCurrentContext() != IntPtr.Zero) Wgl.MakeCurrent(IntPtr.Zero, IntPtr.Zero);
            if (modern != IntPtr.Zero) Wgl.DeleteContext(modern);
            if (legacy != IntPtr.Zero) Wgl.DeleteContext(legacy);
            throw;
        }
    }

    public void MakeCurrentForDeviceInitialization()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        IntPtr current = Wgl.GetCurrentContext();
        if (current == IntPtr.Zero) MakeCurrent(Context);
        else if (current != Context) throw new InvalidOperationException("Another WGL context is active on this thread.");
    }

    public IntPtr GetProcAddress(string name)
    {
        IntPtr address = Wgl.GetProcAddress(name);
        if (!InvalidProc(address)) return address;
        return NativeLibrary.TryGetExport(OpenGlLibrary, name, out IntPtr export) ? export : IntPtr.Zero;
    }

    public void MakeCurrent(IntPtr context)
    {
        if (context != Context || !Wgl.MakeCurrent(DeviceContext, context)) throw Error("Could not bind the WGL context to its render thread.");
    }

    public void ClearCurrent()
    {
        IntPtr current = Wgl.GetCurrentContext();
        if (current == IntPtr.Zero) return;
        if (current != Context) throw new InvalidOperationException("Another WGL context is current on the render thread.");
        if (!Wgl.MakeCurrent(IntPtr.Zero, IntPtr.Zero)) throw Error("Could not unbind WGL context.");
    }

    public IntPtr CurrentContext => Wgl.GetCurrentContext();
    public void DeleteContext(IntPtr context)
    {
        if (context != Context || !Wgl.DeleteContext(context)) throw Error("Could not destroy the WGL context.");
        _contextDeleted = true;
    }
    public void SwapBuffers() { if (!Wgl.SwapBuffers(DeviceContext)) throw Error("OpenGL swap buffers failed."); }
    public void SetSyncToVerticalBlank(bool enabled)
    {
        IntPtr address = GetProcAddress("wglSwapIntervalEXT");
        if (address == IntPtr.Zero) return;
        var set = Marshal.GetDelegateForFunctionPointer<SetSwapInterval>(address);
        if (!set(enabled ? 1 : 0)) throw Error("Could not set OpenGL swap interval.");
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (!_contextDeleted)
        {
            if (CurrentContext == Context) ClearCurrent();
            DeleteContext(Context);
        }
        // The CS_OWNDC window releases its private device context when it is destroyed.
        _disposed = true;
    }

    private static bool InvalidProc(IntPtr address) => address == IntPtr.Zero || address.ToInt64() is 1 or 2 or 3 or -1;
    private static Win32Exception Error(string message) => new(Marshal.GetLastWin32Error(), message);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate IntPtr CreateContextAttribs(IntPtr dc, IntPtr share, int[] attributes);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] [return: MarshalAs(UnmanagedType.Bool)] private delegate bool SetSwapInterval(int interval);

    [StructLayout(LayoutKind.Sequential)]
    private struct PixelFormatDescriptor
    {
        public ushort Size, Version;
        public uint Flags;
        public byte PixelType, ColorBits, RedBits, RedShift, GreenBits, GreenShift, BlueBits, BlueShift, AlphaBits, AlphaShift;
        public byte AccumBits, AccumRedBits, AccumGreenBits, AccumBlueBits, AccumAlphaBits, DepthBits, StencilBits, AuxBuffers, LayerType, Reserved;
        public uint LayerMask, VisibleMask, DamageMask;
        public static PixelFormatDescriptor Create() => new() { Size = (ushort)Marshal.SizeOf<PixelFormatDescriptor>(), Version = 1,
            Flags = PfdDrawToWindow | PfdSupportOpenGL | PfdDoubleBuffer, PixelType = 0, ColorBits = 32, AlphaBits = 8, LayerType = 0 };
    }

    private static class Wgl
    {
        [DllImport("user32.dll", SetLastError = true)] internal static extern IntPtr GetDC(IntPtr window);
        [DllImport("gdi32.dll", SetLastError = true)] internal static extern int ChoosePixelFormat(IntPtr dc, in PixelFormatDescriptor descriptor);
        [DllImport("gdi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool SetPixelFormat(IntPtr dc, int format, in PixelFormatDescriptor descriptor);
        [DllImport("gdi32.dll", EntryPoint = "SwapBuffers", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool SwapBuffers(IntPtr dc);
        [DllImport("opengl32.dll", EntryPoint = "wglCreateContext", SetLastError = true)] internal static extern IntPtr CreateContext(IntPtr dc);
        [DllImport("opengl32.dll", EntryPoint = "wglDeleteContext", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool DeleteContext(IntPtr context);
        [DllImport("opengl32.dll", EntryPoint = "wglMakeCurrent", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool MakeCurrent(IntPtr dc, IntPtr context);
        [DllImport("opengl32.dll", EntryPoint = "wglGetCurrentContext")] internal static extern IntPtr GetCurrentContext();
        [DllImport("opengl32.dll", EntryPoint = "wglGetProcAddress", CharSet = CharSet.Ansi)] internal static extern IntPtr GetProcAddress(string name);
    }
}
