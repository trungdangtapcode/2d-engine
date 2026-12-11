# Bridge Run

Bridge Run is a side-view platformer built with the same Engine2D manifest, scene, and scripting APIs as the other samples.

## Game

Move with A/D or the arrow keys. Press Space to jump across the broken bridge, collect the three amber beacons, and reach the green gate. Press R to restart after finishing.

## What this project demonstrates

- A data-authored scene with ordinary entities and transform components.
- A dynamic player body under the scene's downward Box2D gravity.
- Static bridge segments and trigger colliders for pickups and the exit.
- A camera entity that follows the player.
- C# scripts attached by stable type IDs in scene JSON. The scripts own movement, pickup, and win rules.
- A portable project manifest that chooses its startup scene, window and graphics backend.

## Files

- `project.engine2d.json` selects the startup scene and runtime settings.
- `Scenes/Main.scene.json` contains the bridge, player, camera, pickups and exit.
- `Scripts/BridgeGame.cs` contains the game's behavior; `Program.cs` registers scripts and provides headless verification.
- `Assets/Textures/player.png` is the project-owned player sprite.

Create the project with `dotnet run --project <path-to-Engine2D.Cli.csproj> -- init <project-folder> bridge`. Run it with `dotnet run --project <path-to-Engine2D.Cli.csproj> -- run <project-folder>`. Use `validate` in place of `run` to check files and content without opening a game window.
