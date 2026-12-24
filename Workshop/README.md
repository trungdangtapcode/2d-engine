# Workshop · first session

## Run the editor in Visual Studio

1. Clone https://github.com/trungdangtapcode/2d-engine.git on Windows x64. The default branch **main** includes Workshop and Ball Lab. Use Visual Studio Community 2026 with **.NET desktop development** and the SDK in [global.json](../global.json).
2. Open **2D-Engine.sln**, press Ctrl+Alt+L, then right-click **Workshop → Set as Startup Project**.
3. Press **F5**. Visual Studio builds the project and opens the editor. No scripts are required.
4. Click **Open...** and choose **Samples/BallLab**. On a fresh copy, expect six entities, including a green Goal and a stationary basketball. Select **Bouncing Ball** in Hierarchy. Check the gold outline, X 480, Y 150, width and height 56, and radius 28.
5. Stop with Shift+F5. For new work choose **Git → New Branch** with **main** as the base. If you already started a personal branch, keep it. To bring in updates after committing your changes, fetch and merge **origin/main** into your branch.
6. Click **Validate** and check the game and CLI paths before accepting. Workshop finds the CLI from the editor checkout. Use **File → Engine CLI** to select another trusted checkout. Validation runs project code.

## Create and edit a game

Press **Ctrl+N**, select **Star Relay**, choose an empty destination, and name the game **Training**. Click **Create Project**. The game has its own `MyGame.csproj`. Open it directly in Visual Studio to debug gameplay. If you move the folder to a different depth, open its new location in Workshop and review the proposed Runtime reference repair.

| In Workshop | Exercise | Expected result |
| --- | --- | --- |
| **Project → Project Settings → Input** | Select `level1`, click **Add binding**, press F9, then select Digit1 and click **Remove binding**. Apply. | F9 opens Low Orbit. The old number key no longer activates it. Clicking the route still works. |
| **Project → Manage Scenes** | Select The Rift and use **Duplicate**. Enter ID `sector4` and name it Training. Close the dialog. | The copy opens. F6 plays it. F5 still opens Flight Deck. |
| **Project → Scene Settings** | Change room size, gravity, pixels per meter or fixed step. Apply, undo, redo and save. | Only the open scene changes. Use **Project Settings → Window** for the game window dimensions. |
| **Inspector → Properties** | In Low Orbit select Pilot. Set Speed to 75 and Apply. Save and reopen the level. | Speed stays at 75. Clear **Override** to restore the C# default. |
| **Create → Scene Button** | In Flight Deck give a new button ID `trainingButton`, destination Training and an unused shortcut or none. Position it clear of other buttons and save. | Clicking the new button loads Training. Edit its destination, order, marker and tint under **Properties**. |
| **Preview** | Switch between Direct3D 11 and OpenGL. | The menu identifies the active Scene renderer. **Follow project** restores the project choice. Change the player renderer in **Project Settings → Graphics**. |

**Project Settings** writes the manifest on Apply. **Manage Scenes** updates the catalog as each operation succeeds. Removing an entry keeps its scene file. The Inspector, script overrides and room settings change the editable scene until Save or Play. Saving scene data and applying project settings are independent.

**Script properties** compile the trusted game on the first inspection or after script edits. A separate process reads exported `[SceneProperty]` fields, including their defaults when available. Constructors and getters can run there. If compilation fails, check Output and fix the source. Refresh Scripts to discard cached metadata. The editor keeps the previously stored overrides.

## Project Assets

![Project Assets showing Pilot.png and its references across Star Relay levels](../docs/readme/project-assets.png)

1. Select an entity and click **Assets**. Click **Thumbnails** to switch views. Search for `Pilot` and select the image to see all scene references.
2. Choose **Use selected** or double-click a PNG to assign it. **Clear sprite** keeps the sprite and clears the texture path. Undo and Redo affect the assignment. Save the scene before moving files.
3. To import a new image, select its destination in the tree. **New folder** creates a subfolder. **Import PNG** copies the file without replacing an existing file. Select it and use it on any sprite.
4. **Move / Rename** lists affected scenes and possible C# string references. Review them before confirming. **Replace PNG** replaces image data at the same path. **Delete** blocks files still used by scene sprites.
5. **Asset root** previews a change of the project image folder. Paths stored as literals in C# need manual review. If a missing scene or texture blocks Open, choose a replacement inside the project in the repair dialog. Repair reads project data without running scripts.

The asset browser covers PNG textures. Use the Scripts list for C# and Manage Scenes for scene files.

### Existing games and input actions

Existing projects keep their source files on Open. To support rebinding, create an action in **Project Settings → Input** and update the game script once. Use `context.Input.IsActionDown("right")` for held movement and `context.Input.WasActionPressed("jump")` for a single jump. The [Bridge Run controller](../Samples/BridgeRun/Scripts/BridgeGame.cs) demonstrates both. A script polling a physical key directly will keep using that key. The original tutorial sources retain their original control scheme.

## Editor shortcuts

| Shortcut | Action |
| --- | --- |
| Ctrl+N | Create a project from Empty or one of five game samples. |
| Ctrl+O | Open a game folder. |
| Ctrl+S | Save the current scene. Apply Inspector changes first. |
| Ctrl+Z | Undo the last scene edit. |
| Ctrl+Y or Ctrl+Shift+Z | Redo the last undone edit. |

Undo and Redo stay with editable text and number fields while typing. Focus Scene or Hierarchy to use scene history. The four transform icons in Free View show their names and shortcuts on hover.

## Scene and entity scripts (T18)

Use a copy of Ball Lab under `Practice/Ball Lab T18` to keep the sample project reference at the same depth. Only open trusted game projects in Visual Studio.

| Select in Hierarchy | Inspector | Example |
| --- | --- | --- |
| **Main**, the scene root | Scene Script · `ISceneScript` | Set up a round with `OnEnter`. Use `OnUpdate` for the timer and `OnExit` for cleanup. |
| **Bouncing Ball**, **Main Camera** or another entity | Entity Script · `IGameScript` | **Edit Script** on Bouncing Ball opens `Scripts/BallController.cs` in the game's `MyGame.csproj`. |

1. Select **Main → Create Script...**. Keep **Scene**, enter class **RoundTimer** and ID **round.timer**, then press **Create**. This writes `Scripts/RoundTimer.cs` and opens it in Visual Studio. The game stays outside the engine solution.
2. Put `System.Console.WriteLine("Round started");` inside `OnEnter`. Save the source in Visual Studio with **Ctrl+S**.
3. In Workshop, select **RoundTimer (round.timer) → Add Script → Save**. Reopen the project and click **Main** to check the binding. **Play Scene** compiles the game. Look for the message in Output.
4. Select **Floor**, create an **Entity** script and attach it the same way. The picker filters scripts by the selection. **Remove Script** leaves the file on disk. Undo restores the binding and its saved properties.
5. To test navigation, temporarily add `#error T18_check` at the top of a script, save and click **Play Scene**. Double-click the CS1029 line in Output. Remove the directive, save and retry.

**Refresh** rescans `Scripts/` and its subfolders. Double-click a file in Scripts to edit it, including helper files. Discovery reads C# syntax without compiling the game. Use a literal `[GameScript("id")]` on a public concrete class directly implementing the appropriate interface with a public parameterless constructor. Duplicate IDs are excluded. A missing binding stays in the scene until you explicitly remove or replace it.

**Save** writes the current scene's JSON. The root stores `script` for the scene, and each entity can store its own `script`. The stable ID connects the binding to its class. **Properties** edits the selected binding's overrides. See the [runtime lifecycle](../core/ENGINE2D.md#one-script-for-a-scene).

## Inspector and components (T24)

Select an entity, edit any combination of tabs, then click **Apply** before changing selection.
One **Undo** reverses the entire Apply. **Save** writes the current scene to disk.
If validation fails, correct the values shown in the Inspector and click **Apply** again.

| Control | Effect |
| --- | --- |
| New ID (optional) under Hierarchy | Type an ID before **Add** or **Copy**, or leave it blank to generate one. Editing Name leaves the ID intact. |
| ID → Rename | Update this scene's child links, active camera, camera targets, scene and entity script properties declared as entity references. Review literal strings in custom C# separately. |
| Hierarchy → Groups | Select a member, enter comma-separated tags and Apply. Use Find group to list members. Copy preserves groups, components, script and property overrides. |
| Pose | Change position, dimensions, angle and scale. World / Local switches the transform space. |
| Sprite | Set RGBA channels from 0 to 1 and draw layer. **Choose PNG** reuses a project file. **Clear** restores solid color. **Import PNG** immediately copies and assigns an external file to an applied sprite. Undo restores the assignment and keeps the file. |
| Physics | Add a body and one collider. Dynamic bodies require a shape. Paired values are X then Y. **Match sprite size** leaves box dimensions linked. Uncheck it for an independent hitbox. |
| Camera | Set zoom, Follow target and world offset. **Active game camera** controls Play. Free View only changes the editor. Activate another camera before disabling or removing the active one. |
| Scene root | Set scene gravity in pixels per second squared and click **Apply gravity**. An Empty project starts at zero. Set Y to 900 to make dynamic objects fall. |

Use **Add Component** or the first checkbox on each tab. To remove a component, uncheck it and apply. Removing a body also removes its collider. Set Collider to **None** to remove only the shape from a static or kinematic body.

### Create the Ball Lab trigger (T09)

1. Open a copy of Ball Lab without an existing `goal`. Type `goal` in **New ID** and click **Add**.
2. Type **Goal** in Name. Set X to 800, Y to 440, Width to 100 and Height to 88.
3. In **Sprite**, keep the solid color. Set Layer to 1 and Red, Green, Blue, Alpha to 0.1, 0.8, 0.4, 0.65.
4. Choose **Add Component → Box collider**. In Physics, choose **Static**, check **Is Trigger** and keep **Match sprite size** checked.
5. Click **Apply**, then **Save**. Reopen the scene and check the green area. A trigger reports overlap without blocking the ball. The win rule belongs to the game script.

### Win and restart Ball Lab (T12)

In `Samples/BallLab`, select **Goal** and check that **Entity Script** shows
`Goal (lab.goal)`. To reconnect it, choose that script, click **Add Script**
and **Save**. Leave **Bouncing Ball** bound to `lab.ball`.

Press **Play Scene**. Steer into the green area with **D**. The Game tab shows
**You win! Use the configured restart action.** Press **R** with the default bindings to restart and clear the message.
For a second check, move Goal to X = 180, Apply and Save. The old position
on the right should stay silent. Steer left with **A** to win. **Build**
exports the same behavior with the message in the standalone window title.

## Scene hierarchy (T20)

See [T29 — Build Star Relay from Empty](../Samples/StarRelay/README.md#build-from-empty-in-workshop-t29) for a complete exercise using the editor.

Open a fresh Ball Lab. The scene node is the top of the tree. Old scenes start with every entity directly under it.

| Action | Result |
| --- | --- |
| Click the ball in Scene or select **Bouncing Ball** in Hierarchy | The selection and Inspector follow each other. Expand or collapse with the arrow keys. |
| Drag **Bouncing Ball** onto **Floor**, or choose **Floor** under **Parent** | The ball becomes a child. World X/Y remain 480 and 150. |
| Switch **World** to **Local** above Name | The ball is 0 pixels across and 350 pixels above Floor. Local X/Y read 0 and -350. |
| Select **Floor**, change X to 500 and click **Apply** | Both move 20 pixels right. The ball's world X becomes 500. |
| Edit **Angle** or **Scale** on the parent | Children rotate clockwise or scale around its center. Width, height and collider radius stay in local units. |
| Drag the ball onto **Main** or choose **(Scene root)** | The ball keeps its world position, angle and size. |
| Use **Undo**, **Redo**, **Save**, then reopen | Check the branch and its coordinates. Move children out before deleting a parent. Copy duplicates one entity beside its source. |

Scene files keep the original entity order for rendering. The optional `parentId` references an entity in the same scene. Position and angle in JSON are local to that parent. Uniform `localScale` defaults to 1. Cycles and chains longer than 128 parent links are rejected.

Scripts read and write world `Position` and `RotationRadians`. Use `LocalPosition`, `LocalRotationRadians` and `LocalScale` for relative edits. A dynamic rigidbody starts at its composed world pose. Box2D then controls its motion. Attach a sprite without a rigidbody to make it follow a simulated body rigidly. A camera's Follow target controls its center and Zoom controls its lens.

## First independent change

These exercises can run separately. The initial shell already wires Open, selection and Validate.
Implement one row and press F5 to try the listed experiment. For automated checks use **checks/Check-Workshop.cmd** after closing the editor.
A green baseline alone cannot confirm new button behavior.

| Owner | Branch and files | First change | How to verify |
|---|---|---|---|
| [TV1 · #2](https://github.com/trungdangtapcode/2d-engine/issues/2) | `feat/tv1-session` · EditorSession.cs, ../checks/Workshop.Checks/Program.cs | Add Dirty, Move(Vector2) and Save(). Test using an isolated copy. | Move the ball from 480 to 500, check Dirty, save and reload the copy. Keep the original at 480. |
| [TV2 · #3](https://github.com/trungdangtapcode/2d-engine/issues/3) | `feat/tv2-inspector` · MainForm.cs and Designer | Show the Radius label and field together only for a circular collider. Check resize and keyboard order. | Select Bouncing Ball, Floor, then Bouncing Ball. Expect 28, hidden, 28. |
| [TV3 · #4](https://github.com/trungdangtapcode/2d-engine/issues/4) | MainForm.View.cs and Preview.cs | Render authored sprites in the Scene panel. | Resize Workshop and switch between Scene and Game. The ball stays round and stationary. Record the device name from Output. |
| [TV4 · #5](https://github.com/trungdangtapcode/2d-engine/issues/5) | `feat/tv4-validation` · MainForm.Play.cs and PlayService.cs | Show result, elapsed time and folder in Output. Keep CLI errors visible. | Validate a good copy, remove its image after opening, validate again, restore and retry. Expect PASS, FAIL with path, PASS. |

## Select a sprite in Scene

1. Open a fresh Ball Lab and click the basketball in **Scene**. **Hierarchy** selects Bouncing Ball and **Inspector** shows X 480 and Y 150. Clicking the same row gives the same outline.
2. Click the empty area between the ball and floor. The highlight and Inspector values clear. Resize the window and click the ball again.
3. For overlapping sprites the last drawn enabled sprite wins. Picking uses the rotated rectangle, including transparent pixels. The gold outline and non-sprite entities are excluded.

To trace a click in Visual Studio, set a breakpoint in `MainForm.View.cs → ViewPointerButtonChanged`. The native viewport reports client pixels. `ScreenToWorld` converts them to room coordinates, `Preview.Pick` finds the sprite and the existing list selection handler updates the Inspector. Selection leaves the scene and Undo history unchanged.

## Transform tools (T19)

Open **Scene → Free View** and select a sprite. Click a tool above the viewport, or focus the viewport and use the keys below. Move is active when Workshop starts.

| Tool | Gesture | Result |
| --- | --- | --- |
| Select (Q) | Click a sprite or empty space | Select or clear without dragging. |
| Move (W) | Drag the sprite or the center diamond | Move freely from the grab point. The red arrow locks to world X, the green arrow to world Y (down). |
| Rotate (E) | Drag the blue ring | Rotate clockwise about the center. The marker and Inspector show the angle. Hold Ctrl to snap to 15° steps. |
| Resize (R) | Drag a corner or edge midpoint | Keep the opposite handle fixed. Shift keeps proportions, Alt keeps the center, Shift+Alt does both. |
| Snap | Hold Ctrl during Move or Resize | Snap the center or moving handle to the 16-unit room grid before applying axis or aspect constraints. |

One release creates one Undo entry. Esc or losing focus cancels an unfinished drag. The Inspector follows the edit as you drag. Click **Save** to persist it. Camera icons still move with W. When looking through a camera, return to Free View to edit sprites. In Game, R remains available to the game script.

To check the hitbox, select Bouncing Ball and resize the sprite. **Physics → Radius** stays at 28. A box with **Match sprite size** checked follows the sprite. Clearing that checkbox keeps its custom dimensions independent.

## Move a sprite and check Undo (T08 · K02)

1. In a fresh Ball Lab, choose **Move** and grab **Bouncing Ball** away from the arrows. Drag it toward the floor. The same point on the ball stays under the pointer. Watch X and Y update in **Inspector**.
2. Release the left button. Press **Undo** once to return to (480, 150), then **Redo** once to restore the endpoint. Undo again and drag to a different position. Redo should now be disabled.
3. Click **+** to reach 125% and repeat. Use **–** to zoom out or click the percentage to fit the room. The range is 25% to 400%. This changes only the Scene view and leaves the game camera untouched.
4. Press **Esc** during a drag to cancel it. Switching away from Workshop also cancels it. A normal release outside the panel commits the move, even beyond the room. Use **Undo** to bring the sprite back.

In Visual Studio, put breakpoints in `SceneDrag.Move` and `EditorSession.FinishEdit`. Each move uses the displacement from the initial press in room coordinates. Only a completed drag with a changed position adds an Undo entry. Use **Save** to persist the change.

## Navigate and edit cameras (T08+)

Open **Samples/BallLab** and stay on the **Scene** tab. The list above the viewport starts in **Free View**. This view belongs to the editor. Middle-drag pans and the wheel zooms around the pointer. Focus the scene or Hierarchy and press **F** to frame the selection or **Home** to fit the room. Both shortcuts return to Free View.

1. Select **Main Camera** in Hierarchy or drag its camera icon above the small crosshair. The crosshair marks the center. The frame shows the game window at the current lens zoom. For a following camera, moving it edits the offset from its target.
2. In **Inspector → Camera**, set **Lens zoom** to 1.5 and click **Apply**. The yellow rectangle shrinks to 640 × 360 room units for a 960 × 540 game. **Camera Preview** shows the authored scene without running gameplay scripts.
3. To compose a shot using the editor, pan and zoom in Free View. With a camera selected, click **Align Camera to View**. This copies the center and screen scale in one Undo step. The game aspect ratio defines the crop.
4. Choose a camera in the view list. The viewport shows its framing with black bars where needed. The camera marked **(active)** still controls Play. Selecting another view never changes that assignment.
5. Turn on **Lock Camera to View** to edit the viewed camera with middle-drag, wheel or the zoom buttons. Release to commit a pan, or press **Esc** to cancel it. Each wheel event changes the lens and center together. **Undo** and **Redo** restore both. **Save** writes applied edits.
6. Select **Free View** to restore your earlier editor view. Switching scenes resets the view and lock.

The navigation math follows Ember's `EditorViewModel.PanByPixels` and `ChangeCameraZoom`. Workshop uses a room-relative scale for free navigation and shares `CameraProjection.Fit` with the embedded player. Scene guides and the Inspector preview use Direct3D 11 through `GraphicsViewport`. Each viewport owns its texture handles.

## How the files cooperate

Open **Samples/StarRelay**. The **Scene** list shows each manifest name and ID.
Choose **The Rift (level2)**, edit Pilot, click Apply and Save, then reopen the
scene. Only Level2.scene.json changes. On a switch, Yes saves applied edits,
No discards them and Cancel stays in the current scene. A new document clears
selection and undo history. The project startup scene stays on Flight Deck.

With Workshop focused, **Play Scene** (F6) launches the Debug player with
`--scene level2`. **Play Project** (F5) passes no scene override and opens
Flight Deck. The game uses the scene's active camera, including any applied
camera position edits. Zooming the editor view has no effect on that camera.

**Scene** displays the authored sprites through Direct3D 11. **Game** shows the launch targets and
switches to the current play session while the game runs. Stop returns
to Scene. You can inspect the authored scene during play with editing locked.

The Debug player owns a child window in the **Game** tab. Click the game to
focus it. The player fits the project window's aspect ratio and applies the
same camera scale to rendering and pointer input. Selecting Scene suspends
the hidden player. Select **External window** before Play for standalone use.
The Release export opens its own window.

**Pause** waits for the player to acknowledge the command. **Step** advances
one fixed simulation tick while paused. **Resume** continues normally.
Click the game to restore keyboard focus after using the toolbar.
The editor owns the process and sends commands through its redirected input.
The player replies on standard output after applying each command on the
simulation thread. Closing the input pipe ends the session. Stop discards
runtime changes and preserves the editor's selection.

The split between authoring data and play state follows Ember Studio's
`EditorViewModel.Play` and `GameSession.CreateForPlay`. The host and control
flow adapt the separate player approach described in
[the Play Mode design notes](https://github.com/trungdangtapcode/2d-engine/issues/27).
The WinForms panel supplies the parent handle at
[window creation](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-createwindowexw).
No WPF or Stride dependency is required.

- MainForm.cs creates one EditorSession after a successful Open. All partial MainForm files share the same `doc`. Only TV2 edits the Designer and the constructor. Do not duplicate event subscriptions.
  - MainForm.View.cs owns the Scene panel's GPU viewport. The editor and player share SceneSprites for texture loading and layer order. SceneView.Fit centers the room independently of the game camera. At 480 × 270 the default ball center projects to (240, 75). At 600 × 270 it projects to (300, 75).
- Open Star Relay, switch scenes, then reopen Ball Lab. Check that the textures and selection belong to the current scene. If the preview fails, read the error in Output and reopen the project to retry.
- **Play** saves applied changes and calls the CLI's `prepare-play` command. It starts the validated Debug executable from `bin/Debug/net10.0-windows`. Stop requests a normal window close.
- **Build** saves applied changes and publishes a Release to `Build/MyGame.exe` without launching it. **Validate** checks the project on disk. Click Apply and Save first to include Inspector changes.

## Troubleshooting

- Missing Workshop or Ball Lab usually means the wrong branch. Check the current branch and open the solution at the repository root.
- If a console starts on F5, select Workshop as the startup project again. F7 opens code and Shift+F7 opens the Designer. Expand MainForm.cs or search by file name with Ctrl+T.
- If build fails, open **View → Output → Build**, copy the first error and include your branch and changed files when asking for help.
- Close the app before rebuilding. If packages fail to restore, verify the SDK and access to NuGet.
- Send your branch, commit, check result and one observed before/after result to the group. Keep #2–#5 open until all acceptance criteria have been verified.
