<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/banner-dark.webp">
  <source media="(prefers-color-scheme: light)" srcset="docs/readme/banner-light.webp">
  <img src="docs/readme/banner-dark.webp" width="100%" alt="2D Engine">
</picture>

<p align="center">
  <a href="Samples/BallLab/Scripts/Goal.cs"><img src="docs/readme/tech/csharp.svg" alt="C#" height="28"></a>
  <a href="global.json"><img src="docs/readme/tech/dotnet.svg" alt=".NET 10" height="28"></a>
  <a href="Workshop/MainForm.Designer.cs"><img src="docs/readme/tech/winforms.svg" alt="WinForms" height="28"></a>
  <a href="Workshop/ScriptCatalog.cs"><img src="docs/readme/tech/roslyn.svg" alt="Roslyn" height="28"></a>
  <a href="core/Engine2D.Core/Box2DWorld2D.cs"><img src="docs/readme/tech/box2d.svg" alt="Box2D.NET" height="28"></a>
  <a href="core/Engine2D.Graphics/Engine2D.Graphics.csproj"><img src="docs/readme/tech/veldrid.svg" alt="Veldrid" height="28"></a>
  <a href="Workshop/MainForm.View.cs"><img src="docs/readme/tech/direct3d.svg" alt="Direct3D 11" height="28"></a>
  <a href="core/Engine2D.Graphics/WglContextOwner.cs"><img src="docs/readme/tech/opengl.svg" alt="OpenGL" height="28"></a>
</p>

<p align="center">
  <strong>A C# game engine and WinForms scene editor for Windows.</strong><br>
  <a href="#workshop-demo">Demo · 4:29</a> ·
  <a href="#quick-start">Quick start</a> ·
  <a href="#sample-games">Sample games</a> ·
  <a href="#architecture">Architecture</a> ·
  <a href="Workshop/README.md">Workshop guide</a> ·
  <a href="core/ENGINE2D.md">Engine API</a> ·
  <a href="#showcase">Showcase</a> ·
  <a href="#team">Team</a>
</p>

**Workshop** lets you place sprites, edit colliders and cameras, and attach C# scripts to scenes or entities. Play a single level while you edit it, or start the full game from its menu. Both use the same scene files and runtime.


  <img width="1920" height="1080" alt="image" src="https://github.com/user-attachments/assets/e94c0310-13ee-4f0a-89ef-35d30ccded81" />

## Workshop demo

[**Watch Star Relay from Empty to EXE**](https://raw.githubusercontent.com/trungdangtapcode/2d-engine/main/Demo/StarRelay/StarRelay-Workshop.mp4) · [Download the inputs](https://raw.githubusercontent.com/trungdangtapcode/2d-engine/main/Demo/StarRelay/Material.zip) · [Chapters and setup](Demo/StarRelay/)

[![Workshop showing the Crown Array formation and the Pilot inspector during the recorded demo](Demo/StarRelay/preview.jpg)](https://raw.githubusercontent.com/trungdangtapcode/2d-engine/main/Demo/StarRelay/StarRelay-Workshop.mp4)

The recording starts with **File → New Project → Empty**, 17 PNGs and two C# scripts. Watch the editor build the menu and three levels, then jump to **03:48** for the Windows export. The demo uses automated WinForms controls and Vietnamese captions.

## Quick start

Use **Windows x64**, **Visual Studio Community 2026** with the **.NET desktop development** workload, and the **.NET 10 SDK** specified in [global.json](global.json).

1. Clone this repository and open [2D-Engine.sln](2D-Engine.sln). In Solution Explorer, right-click **Workshop**, choose **Set as Startup Project**, then press <kbd>F5</kbd>.
2. In Workshop, choose **Open** and select the [Samples/StarRelay](Samples/StarRelay/) folder. Choose **The Rift (level2)** in the Scene list.
3. Click **Play Scene**. If prompted, select [Engine2D.Cli.csproj](tools/Engine2D.Cli/Engine2D.Cli.csproj) and verify the project paths. Play compiles and runs the game's C# code.
4. Click inside **Game**. Move with <kbd>A</kbd> and <kbd>D</kbd>, and hold <kbd>Space</kbd> to fire. Click **Stop** to return to the editor.

| In Workshop | What happens in Star Relay |
| --- | --- |
| <kbd>F6</kbd> **Play Scene** | Opens The Rift directly, with the scene's active camera. |
| <kbd>F5</kbd> **Play Project** | Opens Flight Deck, the startup scene in the [manifest](Samples/StarRelay/project.engine2d.json). |
| **Build** | Publishes a Windows x64 Release to `Samples/StarRelay/Build/`. Run `MyGame.exe` from that folder. |

To work on the game alone, open [MyGame.csproj](Samples/StarRelay/MyGame.csproj) directly in Visual Studio. Its project reference points to the runtime in this repository.

## Sample games

Open any folder below in Workshop and click **Play Project**. To play directly in Visual Studio, open the folder's `MyGame.csproj` and press <kbd>F5</kbd>.

| Project | Try this | Source | CLI preset |
| --- | --- | --- | --- |
| [Star Relay](Samples/StarRelay/) | Pick a sector, dodge incoming fire and clear the fleet. | [Menu button bindings](Samples/StarRelay/Scenes/Menu.scene.json) · [Fleet](Samples/StarRelay/Scripts/Squadron.cs) | `starrelay` |
| [Ball Lab](Samples/BallLab/) | Click to push the ball into the green trigger. Press <kbd>R</kbd> to restart. | [Ball](Samples/BallLab/Scripts/BallController.cs) · [Goal](Samples/BallLab/Scripts/Goal.cs) | `balllab` |
| [Bridge Run](Samples/BridgeRun/) | Jump between platforms, collect three beacons and reach the gate. | [Movement and triggers](Samples/BridgeRun/Scripts/BridgeGame.cs) | `bridgerun` |
| [Relic Rooms](Samples/RelicRooms/) | Navigate a top-down maze, collect three relics and find the exit. | [Movement and pickups](Samples/RelicRooms/Scripts/RelicRooms.cs) | `relicrooms` |
| [Bellbound](Samples/Bellbound/) | Jump gaps, collect coins, stomp beetles and ring the summit bells. | [Runner](Samples/Bellbound/Scripts/Runner.cs) | `bellbound` |

The CLI accepts the same folders. From the repository root, run a sample directly or create a separate copy for editing.

```powershell
dotnet run --project .\tools\Engine2D.Cli -- run .\Samples\BridgeRun
dotnet run --project .\tools\Engine2D.Cli -- init .\Practice\MyBridge bridgerun
```

The CLI embeds the sample files when it builds. Changes under `Samples/` will appear in new copies after recompiling the CLI. The original names `bridge` and `topdown` still work for Bridge Run and Relic Rooms.

## Create a game

In Workshop choose **File → New Project** or press <kbd>Ctrl</kbd>+<kbd>N</kbd>. Pick **Empty** or any sample above. Use **Project** for scenes and input bindings, **Assets** for the [PNG browser](Workshop/README.md#project-assets) and **Create → Scene Button** for a route between levels.

### From the CLI

Run these commands in PowerShell from the repository root. Choose an empty destination for each new project.

```powershell
dotnet build .\2D-Engine.sln -c Release
$cli = '.\tools\Engine2D.Cli'
dotnet run --project $cli -c Release --no-build -- init .\Practice\MyGame empty
dotnet run --project $cli -c Release --no-build -- validate .\Practice\MyGame
dotnet run --project $cli -c Release --no-build -- build .\Practice\MyGame
```

Open `Practice\MyGame` in Workshop. The [Ball Lab walkthrough](tutorial/engine2d-ball-lab/COMMANDS.md) covers the first texture, scene and script. To distribute a build, copy the entire `Build` folder. The target machine needs the .NET 10 x64 runtime.

### How a script reaches the game

In Ball Lab, select **Goal → Edit Script**. Visual Studio opens [Goal.cs](Samples/BallLab/Scripts/Goal.cs). The ID `lab.goal` links the class to the trigger in [Main.scene.json](Samples/BallLab/Scenes/Main.scene.json).

```csharp
using Engine2D.Core;

[GameScript("lab.goal")]
public sealed class Goal : IGameScript
{
    public void OnUpdate(GameContext context, float deltaTime)
    {
        if (context.GetTriggerOverlaps().Contains("ball"))
            context.SetStatusText("You win! Use the configured restart action.");
    }
}
```

Move Goal to the other side of the room, click **Apply → Save**, then play again. The win condition follows the collider because the script checks overlaps on its own entity.

## Architecture

| Module | Technology | Responsibility |
| --- | --- | --- |
| [Workshop](Workshop/) | WinForms · Roslyn 5.3.0 | Scene hierarchy, Inspector, transform tools, undo history, C# script discovery and Play controls |
| [Engine2D.Core](core/Engine2D.Core/) | Box2D.NET 3.1.654 · System.Numerics | Rigid bodies, collision detection, transforms, camera follow, input actions and script lifecycle |
| [Engine2D.Graphics](core/Engine2D.Graphics/) | ppy.Veldrid · Direct3D 11 · OpenGL | GPU sprite rendering, textures and viewport management |
| [Engine2D.Runtime](core/Engine2D.Runtime/) | Win32 · System.Text.Json · System.Drawing.Common | Native game window, manifest loading, PNG decoding, input capture and the game loop |
| [Engine2D.Cli](tools/Engine2D.Cli/) | .NET SDK · MSBuild | Project templates, validation, Debug preparation and Release publishing |

Workshop uses **Direct3D 11** for the Scene viewport. The player reads its graphics backend from the game manifest. During Play, the player runs in a separate process and simulates a copy of the scene. Stop returns you to the saved design.

## Run tests in Visual Studio

1. Open `2D-Engine.sln`, let NuGet restore the packages and build the solution with **Ctrl+Shift+B**.
2. Open **Test → Test Explorer**. Group by **Project** to see `Engine2D.Checks`, `Workshop.Checks` and `BallLab.PointerProbe`.
3. Choose **Run All Tests**, or right-click a test and choose **Debug** to step through it with breakpoints.

For a quick run, [filter by trait](https://learn.microsoft.com/en-us/visualstudio/test/run-unit-tests-with-test-explorer#search-and-filter-the-test-list) to exclude `Integration`, then run the visible tests. The integration tests compile temporary game copies under `Practice/`, check scene launch and validate Release exports. They take longer and run project code. Run them in a trusted checkout.

The Ball Lab tests use the [reference scene](checks/Fixtures/BallLab/Scenes/Main.scene.json) with the sample's real scripts. To test a scene you edited in Workshop, run the pointer probe with your project folder as shown below.

<details>
<summary><strong>Run checks without opening a game window</strong></summary>

```powershell
dotnet test .\2D-Engine.sln
dotnet test .\2D-Engine.sln --filter "TestCategory!=Integration"
dotnet run --project .\checks\BallLab.PointerProbe -- .\Samples\BallLab
dotnet run --project .\Samples\StarRelay -c Release -- --verify-gameplay
```

These checks exercise the engine, editor geometry and scene handling, and all three Star Relay levels. Viewport rendering and desktop input require a separate interactive test.

</details>

## Showcase

**Workshop · The Rift**

The Pilot is selected in the scene hierarchy. The red and green handles move the ship along the world axes.

[![Workshop showing Star Relay's second sector with the Pilot selected, move handles and transform Inspector](docs/readme/workshop.webp)](docs/readme/workshop.webp)

| Star Relay · Flight Deck | Star Relay · Crown Array |
| :--- | :--- |
| [![Flight Deck menu with Low Orbit selected](docs/readme/flight-deck.webp)](docs/readme/flight-deck.webp) | [![The ship firing through the third sector's drone formation](docs/readme/crown-array.webp)](docs/readme/crown-array.webp) |
| Choose a sector with the mouse or number keys. | The third sector in the standalone player. |

**Ball Lab · Free View**

The rotation ring shows a 30° turn. Hold <kbd>Ctrl</kbd> while rotating to snap in 15° steps.

[![Ball Lab with the basketball rotated 30 degrees and the angle visible in the Inspector](docs/readme/ball-lab.webp)](docs/readme/ball-lab.webp)

| Bridge Run · First jump | Relic Rooms · West corridor |
| --- | --- |
| [![Runner in midair after collecting the first beacon](docs/readme/bridge-run.png)](docs/readme/bridge-run.png) | [![Explorer facing the maze with three amber relics in view](docs/readme/relic-rooms.png)](docs/readme/relic-rooms.png) |

## Team

**IT008 · Visual Programming** · UIT

| Member | Full name | Student ID | Role and responsibilities |
| :---: | --- | --- | --- |
| TV1 | Nguyễn Lưu Anh Kiệt | `25520954` | **Editor state and scene management**<br>Project loading, scene persistence, entity hierarchy, script bindings and undo/redo history. |
| TV2 | Phạm Quốc Toàn | `25521873` | **WinForms UI and Inspector**<br>Workshop layout, property editors, component controls, PNG import and the script browser. |
| TV3 | Lê Đức Minh | `25521098` | **Scene viewport and interaction**<br>GPU preview, sprite picking, camera navigation, transform handles and viewport testing. |
| TV4 | Nguyễn Trần Nhật Trung | `23521684` | **Engine architecture and integration**. **Core**: scene model, Box2D physics and C# scripting; **Runtime** : native window, game loop, input and scene transitions; **Graphics**: Veldrid sprite rendering and Direct3D 11 / OpenGL backends; **CLI**: project templates, validation and Windows builds; **Workshop**: Play/Stop, Visual Studio integration, error reporting and export testing.|

## Credits and history

[Dependencies and notices](REUSE.md) · [Ball texture attribution](Samples/BallLab/Assets/Textures/ASSET-LICENSE.txt) · [Light banner](docs/readme/banner-light.webp) · [Dark banner](docs/readme/banner-dark.webp)

The two banner illustrations were generated with GPT Image. The showcase contains captures from Workshop and the games running on Windows.

<details>
<summary>Repository history and compatibility</summary>

This repository grew out of the IT008 Engine2D coursework. The initial commit series reconstructs the original code by subsystem. Its dates were simulated for local review. Each reconstructed commit includes a history trailer.

Older projects with `project.platformer.json` require the original coursework tools. For a new platformer, use the `bridge` preset.

</details>
