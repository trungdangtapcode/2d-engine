# Relic Rooms

Relic Rooms is a small top-down game built on the generic Engine2D workspace. It uses the same entities, Box2D bodies, scripts, renderer and native runtime as Bridge Run, with a different authored scene and game-specific C# behavior.

## Game

Move with WASD or the arrow keys. Navigate around the stone walls, collect all three relics, and reach the exit. Press R to restart after finishing.

## What this project demonstrates

- Free movement on both world axes with a zero-gravity Box2D world.
- Dynamic player physics and static box colliders for the maze walls.
- Trigger colliders for collectibles and the exit.
- An active camera entity with a follow target.
- C# scripts attached by stable type IDs in scene JSON. The scripts own movement, pickup, and win rules.
- The same generic project format used by a different game genre.

## Files

- `project.engine2d.json` selects the startup scene and runtime settings.
- `Scenes/Main.scene.json` contains the maze, player, camera, relics and exit.
- `Scripts/RelicRooms.cs` contains the game's behavior; `Program.cs` registers scripts and provides headless verification.
- `Assets/Textures/player.png` is the project-owned player sprite.

Create the project with `dotnet run --project <path-to-Platformer.Cli.csproj> -- init <project-folder> topdown`. Run it with `dotnet run --project <path-to-Platformer.Cli.csproj> -- run <project-folder>`. Use `validate` in place of `run` to check content without opening a game window.
