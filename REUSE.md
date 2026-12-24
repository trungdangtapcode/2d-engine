# Dependencies and provenance

The three projects under `checks/` use [MSTest 4.0.2](https://github.com/microsoft/testfx/tree/88c9fc53a3b4f0fdf6b29a54e0e9f39dd44d9ede)
(framework and adapter) and [Microsoft.NET.Test.Sdk 18.10.0](https://github.com/microsoft/vstest/tree/5b0c2fc69de12eb4383a7b6b38acab164a2f68fb)
for discovery, execution and debugging in Visual Studio Test Explorer. Both are MIT-licensed.
These references are private to the check projects.

T19 adapts the gesture lifecycle, rotated handle geometry and cursor selection from
Ember Studio's `ViewportGizmo.cs`, `EditorViewModel.Dragging.cs` and
`ViewportCursorPolicy.cs` in the parent repository. Workshop keeps its own
WinForms events and uses existing `GraphicsViewport` sprites for the guides.
The game renderer and scene format remain unchanged.

T18 uses [Microsoft.CodeAnalysis.CSharp 5.3.0](https://www.nuget.org/packages/Microsoft.CodeAnalysis.CSharp/5.3.0)
([Roslyn source](https://github.com/dotnet/roslyn/tree/16f9bd284cd49604ac82998bfe778a8eb16d4347),
[MIT](https://github.com/dotnet/roslyn/blob/16f9bd284cd49604ac82998bfe778a8eb16d4347/License.txt))
in Workshop to [parse C# syntax](https://learn.microsoft.com/en-us/dotnet/csharp/roslyn-sdk/get-started/syntax-analysis)
without loading a game assembly. Runtime validation checks the compiled types.
The Windows launcher uses the locally installed [vswhere](https://github.com/microsoft/vswhere)
and Visual Studio automation to [open a source file](https://learn.microsoft.com/en-us/dotnet/api/envdte.itemoperations.openfile)
and [select the diagnostic location](https://learn.microsoft.com/en-us/dotnet/api/envdte.textselection.movetolineandoffset).
The editor does not redistribute Visual Studio or add Roslyn to exported games.

T20 uses the existing [WinForms TreeView](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.treeview.itemdrag) for selection, expansion and drag events. [Unity SetParent](https://docs.unity3d.com/ja/6000.0/ScriptReference/Transform.SetParent.html) provided the world-pose preservation reference. The scene uses System.Numerics and a positive uniform scale to keep circles round under rotation. No third-party code or packages were added.

The engine grew out of the IT008 coursework. The historical Ember integration at 1738de250e335e5c6e7a36e1eeb07530dbe8112a provides the starting point for the graphics and physics adapters.

| Source | Decision | What it provides |
| --- | --- | --- |
| [Box2D.NET 3.1.654](https://www.nuget.org/packages/Box2D.NET/3.1.654), [source 5efc96d](https://github.com/ikpil/Box2D.NET/tree/5efc96def866edbb4e5a9368d84de5bf8c2dcaca), [MIT](tools/Engine2D.Cli/Notices/Box2D.NET.LICENSE.txt) | Adopt the pinned .NET package already used in Ember. | Body stepping, collision response, mass, friction, restitution and queries. Adapt the pixel/metre conversion and character mover concepts from Ember's `Box2DPhysicsWorld2D.cs`. |
| [ppy.Veldrid 4.9.76-g3cdad6c06a](https://www.nuget.org/packages/ppy.Veldrid/4.9.76-g3cdad6c06a), [source 3cdad6c](https://github.com/ppy/veldrid/tree/3cdad6c06a0d32aa19f24792bd349074021445b9), [MIT](tools/Engine2D.Cli/Notices/Veldrid.LICENSE.txt) | Adopt the pinned driver bindings and adapt Ember's Veldrid sprite pipeline and WGL context ownership. | Direct3D 11 and OpenGL device paths. Replace the WPF surface seam with an HWND adapter usable from WinForms. |
| [MonoGame Samples](https://github.com/MonoGame/MonoGame.Samples) and [official platform documentation](https://docs.monogame.net/articles/getting_started/platforms.html) | Reference only. | The examples and engine cover the genre. WindowsDX and DesktopGL use separate platform packages, which does not preserve the existing shared renderer and child-window lifetime implementation. |
| [MonoGame.Forms](https://github.com/BlizzCrafter/MonoGame.Forms) | Reference only. | The published repo lists a WindowsDX editor integration. Its corresponding GL integration is marked deprecated. |

The HWND uses a private device context so WGL pixel format stays tied to the viewport. Destroy the viewport child after disposing the graphics device and WGL context. [Win32 window class layout](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-wndclassexw) and [private device context lifetime](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-releasedc).

The standalone host uses Win32 for its window and message loop. The runtime
decodes PNG using [System.Drawing.Common 10.0.0](https://www.nuget.org/packages/System.Drawing.Common/10.0.0).
The local CLI bundles the applicable [third-party notices](tools/Engine2D.Cli/Notices)
with each publish. The generated game compiles its controller with the .NET SDK.

## Engine2D

The general scene runtime reuses the same Box2D.NET pin through an adapter in
`Engine2D.Core`. It uses Box2D for rigid bodies and box and circle shapes. The
public entity and scene contracts use `System.Numerics` vectors and pixel
coordinates. The adapter converts to Box2D units and owns the world lifetime.

`Engine2D.Runtime` reuses the Veldrid viewport and native Win32 host from the
IT008 player. `Engine2D.Cli` produces an Engine2D workspace and packages the
same third-party notices. The workspace owns its C# scripts, scene data and
assets. See the [Engine2D guide](core/ENGINE2D.md).
