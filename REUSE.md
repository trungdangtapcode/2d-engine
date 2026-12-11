# Reuse decisions for the IT008 port

The IT008 coursework shares a local 2D backend between an editor and a standalone game. The historical Ember integration at `1738de250e335e5c6e7a36e1eeb07530dbe8112a` provides the starting point for the graphics and physics adapters. The local CLI and native runtime build from the IT008 directory and have no Ember assembly or editor reference.

| Source | Decision | What it provides |
| --- | --- | --- |
| [Box2D.NET 3.1.654](https://www.nuget.org/packages/Box2D.NET/3.1.654), [source 5efc96d](https://github.com/ikpil/Box2D.NET/tree/5efc96def866edbb4e5a9368d84de5bf8c2dcaca), [MIT](core/Platformer.Physics/licenses/Box2D.NET.LICENSE.txt) | Adopt the pinned .NET package already used in Ember. | Body stepping, collision response, mass, friction, restitution and queries. Adapt the pixel/metre conversion and character mover concepts from Ember's `Box2DPhysicsWorld2D.cs`. |
| [ppy.Veldrid 4.9.76-g3cdad6c06a](https://www.nuget.org/packages/ppy.Veldrid/4.9.76-g3cdad6c06a), [source 3cdad6c](https://github.com/ppy/veldrid/tree/3cdad6c06a0d32aa19f24792bd349074021445b9), [MIT](tools/Platformer.Cli/Notices/Veldrid.LICENSE.txt) | Adopt the pinned driver bindings and adapt Ember's Veldrid sprite pipeline and WGL context ownership. | Direct3D 11 and OpenGL device paths. Replace the WPF surface seam with an HWND adapter usable from WinForms. |
| [MonoGame Samples](https://github.com/MonoGame/MonoGame.Samples) and [official platform documentation](https://docs.monogame.net/articles/getting_started/platforms.html) | Reference only. | The examples and engine cover the genre. WindowsDX and DesktopGL use separate platform packages, which does not preserve the existing shared renderer and child-window lifetime implementation. |
| [MonoGame.Forms](https://github.com/BlizzCrafter/MonoGame.Forms) | Reference only. | The published repo lists a WindowsDX editor integration. Its corresponding GL integration is marked deprecated. |

The simple IT008 gameplay project remains the source of truth for the authored level and coin, checkpoint, hazard and goal rules. Native adapter code belongs in the graphics and physics projects. Runtime handles and native resources are not saved in level JSON. Dispose device and world owners on the thread on which they were created. Acceptance for the renderer requires running both APIs through the new HWND surface on supported Windows hardware. Earlier WPF captures and successful compilation do not establish that acceptance.

The HWND uses a private device context so WGL pixel format stays tied to the viewport. Destroy the viewport child after disposing the graphics device and WGL context. [Win32 window class layout](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-wndclassexw) and [private device context lifetime](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-releasedc).

The standalone host uses Win32 for its window and message loop. The runtime
decodes PNG using [System.Drawing.Common 10.0.0](https://www.nuget.org/packages/System.Drawing.Common/10.0.0).
The local CLI bundles the applicable [third-party notices](tools/Platformer.Cli/Notices)
with each publish. The generated game compiles its controller with the .NET SDK.

## Engine2D

The general scene runtime reuses the same Box2D.NET pin through an adapter in
`Engine2D.Core`. It uses Box2D for rigid bodies and box and circle shapes. The
public entity and scene contracts use `System.Numerics` vectors and pixel
coordinates. The adapter converts to Box2D units and owns the world lifetime.

`Engine2D.Runtime` reuses the Veldrid viewport and native Win32 host from the
IT008 player. `Platformer.Cli` produces an Engine2D workspace and packages the
same third-party notices. The workspace owns its C# scripts, scene data and
assets. See the [Engine2D guide](core/ENGINE2D.md).
