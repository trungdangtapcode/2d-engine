# New Game

Open `MyGame.csproj` in Visual Studio Community. `project.engine2d.json`
selects `Scenes/Main.scene.json`. The scene contains a camera entity.

Add entities to that scene, place their PNG textures under `Assets/`, and
put game rules in C# files under `Scripts/`. Register script types before
passing the registry to the runtime in `Program.cs`.
