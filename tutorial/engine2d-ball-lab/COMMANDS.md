# Ball Lab commands

Open PowerShell at this repository root and run the blocks in order in the same window. Choose an
empty destination for `$game`. Open `MyGame.csproj` in Visual Studio
Community after initialization when you want to inspect or edit the files.

## 1. Initialize the starter

```powershell
$cli = (Resolve-Path '.\tools\Platformer.Cli\Platformer.Cli.csproj').Path
$game = Join-Path (Get-Location).Path 'Practice\BallLab'
dotnet --version
dotnet run --project $cli -- init $game empty
```

## 2. Add the texture and project manifest

```powershell
$lab = (Resolve-Path '.\tutorial\engine2d-ball-lab').Path
$textureDir = Join-Path $game 'Assets\Textures'
New-Item -ItemType Directory -Path $textureDir -Force | Out-Null
Copy-Item '.\tutorial\assets\basketball.png' (Join-Path $textureDir 'ball.png')
Copy-Item (Join-Path $lab 'ASSET-LICENSE.txt') $textureDir
Copy-Item (Join-Path $lab 'project.engine2d.json') $game -Force
```

## 3. Add the room

```powershell
Copy-Item (Join-Path $lab 'Scenes\Main.scene.json') (Join-Path $game 'Scenes') -Force
```

## 4. Add the C# script

```powershell
$scripts = Join-Path $game 'Scripts'
New-Item -ItemType Directory -Path $scripts -Force | Out-Null
Copy-Item (Join-Path $lab 'Scripts\BallController.cs') $scripts
```

## 5. Validate and play in Visual Studio Community

```powershell
dotnet run --project $cli -- validate $game
```

Press **F5** in Visual Studio Community with `MyGame` selected. Hold
Left/Right or A/D to set horizontal speed. Left-click inside the viewport
to push the ball toward that room coordinate. Press R to restart and Esc
to close.

## 6. Publish the game

```powershell
dotnet run --project $cli -- build $game
Get-Item (Join-Path $game 'Build\MyGame.exe')
dotnet (Join-Path $game 'Build\MyGame.dll') --validate-content
```

Open `Build\MyGame.exe` in File Explorer to play the published game.

## 7. Customize controls

Use the [Engine2D input action guide](../../core/ENGINE2D.md#input-actions-defined-by-the-project)
to configure project-defined keyboard and mouse controls.