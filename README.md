# 2D Engine

A C# game engine for 2D games, with a scene model, Box2D physics, attached C# scripts, configurable input, and a native Windows player using Direct3D 11 or OpenGL.

| Module | Role |
| --- | --- |
| [Engine2D.Core](core/Engine2D.Core/) | Scene serialization, entities, scripting, input actions, physics, and camera |
| [Engine2D.Runtime](core/Engine2D.Runtime/) | Project manifests, native window integration, input capture, and game loop |
| [Engine2D.Graphics](core/Engine2D.Graphics/) | Veldrid sprite renderer with Direct3D 11 and OpenGL |
| [Engine2D.Cli](tools/Engine2D.Cli/) | Create, validate, run, and publish projects |

## Build and try a project

Use Windows x64 and the .NET 10 SDK specified in [global.json](global.json). Run from the repository root in PowerShell.

~~~powershell
dotnet build .\2D-Engine.sln -c Release
dotnet run --project .\checks\Engine2D.Checks -c Release
$cli = '.\tools\Engine2D.Cli'
dotnet run --project $cli -- init .\Practice\MyGame empty
dotnet run --project $cli -- validate .\Practice\MyGame
dotnet run --project $cli -- build .\Practice\MyGame
~~~

Open the generated project in Visual Studio Community or use the executable under its `Build/` folder.

## Sample games

| Project | What it demonstrates |
| --- | --- |
| [Bridge Run](tools/Engine2D.Cli/Templates/Engine2D/Bridge/) | Side-view platforming with jumping, collisions, and collectibles. Use `init <workspace> bridge`. |
| [Relic Rooms](tools/Engine2D.Cli/Templates/Engine2D/TopDown/) | Top-down movement and trigger interactions. Use `init <workspace> topdown`. |
| [Ball Lab](tutorial/engine2d-ball-lab/) | Rigid-body collisions, bounce, and mouse input. Follow the practice commands below. |

All three use `project.engine2d.json`. Gameplay rules live in each project's C# scripts.

For earlier coursework projects with `project.platformer.json`, use the original coursework tools. For an Engine2D platformer project, start with the `bridge` preset.

- [Build the Ball Lab example](tutorial/engine2d-ball-lab/COMMANDS.md)
- [Engine API and WinForms integration](core/ENGINE2D.md)
- [Third-party versions and notices](REUSE.md)

## Source history

This repository was assembled from the existing IT008 Engine2D coursework. The initial series organizes the extracted code by subsystem. The dates on that series are simulated for local review and do not record when the original code was written. Each reconstructed commit carries a history trailer.
