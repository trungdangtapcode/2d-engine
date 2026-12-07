# Bridge Run

Bridge Run is a small side-view game project built on the generic Engine2D workspace. It is one example of the engine, not a platformer-only project format.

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

Create the project with `dotnet run --project <path-to-Platformer.Cli.csproj> -- init <project-folder> bridge`. Run it with `dotnet run --project <path-to-Platformer.Cli.csproj> -- run <project-folder>`. Use `validate` in place of `run` to check files and content without opening a game window.
