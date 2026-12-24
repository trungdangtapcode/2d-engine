using System.Diagnostics;
using System.Numerics;
using Engine2D.Core;
using Engine2D.Graphics;
using Engine2D.Runtime;
using Workshop;

public sealed partial class WorkshopTests
{
    private static void CheckScriptBindings(string copy)
    {
        var catalog = ScriptCatalog.Scan(copy);
        var ball = catalog.Scripts.Single(s => s.TypeId == "lab.ball");
        var round = catalog.Create("RoundTimer", "test.round", isScene: true);
        var floor = catalog.Create("FloorScript", "test.floor");
        var doc = new EditorSession(copy) { SelectedId = "ball" };
        var original = doc.SelectedScript;
        doc.SetScript(ball);
        Require(!doc.Dirty && ReferenceEquals(doc.SelectedScript, original), "Reselecting the same ID must keep properties.");
        doc.SetScript(floor);
        doc.History(false);
        Require(doc.SelectedScript == original && original!.Properties.ContainsKey("moveSpeed"), "Undo lost script values.");
        doc.SelectedId = null;
        try { doc.SetScript(ball); throw new Exception("Entity binding on a scene."); }
        catch (InvalidOperationException) { }
        doc.SetScript(round);
        doc.SelectedId = "floor";
        doc.SetScript(floor);
        doc.Save();
        var saved = new EditorSession(copy);
        Require(saved.SelectedScript?.TypeId == round.TypeId, "Save lost the scene script.");
        saved.SelectedId = "floor";
        Require(saved.SelectedScript?.TypeId == floor.TypeId, "Save lost the entity script.");
        saved.SetScript(null);
        saved.SelectedId = null;
        saved.SetScript(null);
        saved.History(false);
        Require(saved.SelectedId == null && saved.SelectedScript?.TypeId == round.TypeId, "Scene undo failed.");
        saved.History(true);
        Require(saved.Dirty && saved.Scene.Script == null && File.Exists(Path.Combine(copy, floor.RelativePath)),
            "Detaching should keep source and clear the binding.");
        Console.WriteLine("PASS T18: scene and entity binding, Save, reopen, properties, detach and history.");
    }

    private static void CheckPngImport(string sample, string png, string scratch)
    {
        string root = Path.Combine(scratch, "K03");
        foreach (string relative in new[] { "project.engine2d.json", "Scenes/Main.scene.json", "Assets/Textures/ball.png" })
        {
            string dest = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(Path.Combine(sample, relative), dest);
        }

        var session = new EditorSession(root) { SelectedId = "ball" };
        var ball = session.Selected!;
        string original = ball.Sprite!.AssetPath;
        string bad = Path.Combine(scratch, "bad.png");
        File.WriteAllText(bad, "broken");
        RejectInvalidImage();
        using (var bitmap = new System.Drawing.Bitmap(2, 2))
            bitmap.Save(bad, System.Drawing.Imaging.ImageFormat.Bmp);
        RejectInvalidImage();

        void RejectInvalidImage()
        {
            try { session.ImportPng(bad); throw new Exception("Invalid PNG accepted."); }
            catch (InvalidDataException) { }
            Require(!session.Dirty && ball.Sprite!.AssetPath == original &&
                !Directory.EnumerateFiles(session.Workspace.AssetRootPath).Any(), "Invalid import changed the game.");
        }

        session.ImportPng(png).Validate();
        string first = ball.Sprite.AssetPath;
        session.ImportPng(png).Validate();
        string second = ball.Sprite.AssetPath;
        Require(first != second && second.StartsWith("Assets/") && !second.Contains('\\') &&
            File.Exists(session.Workspace.ResolveAssetPath(first)) && session.Dirty, "Expected two distinct relative PNGs.");
        session.Edit(ball.Name, ball.Position, new(80, 80), 40);
        session.Save();
        string moved = Path.Combine(scratch, "K03 moved");
        Directory.Move(root, moved);
        var reopened = new EditorSession(moved) { SelectedId = "ball" };
        var saved = reopened.Selected!;
        Require(saved.Sprite?.AssetPath == second && saved.Size == new Vector2(80) && saved.CircleCollider?.Radius == 40 &&
            saved.Script?.TypeId == ball.Script?.TypeId && File.ReadAllBytes(png).SequenceEqual(
                File.ReadAllBytes(reopened.Workspace.ResolveAssetPath(second))), "Moved sample lost its sprite or collider.");
        Console.WriteLine("PASS T10 K03: invalid images, unique PNG imports, size and radius after move/reopen.");
    }

    private static void CheckScenePreview(string sample)
    {
        var doc = new EditorSession(sample);
        var scene = doc.Scene;
        var ball = scene.Entities.Single(e => e.Id == "ball");
        ball.Position = new(480, 150);
        foreach (var (width, height, center) in new[] { (480, 270, new Vector2(240, 75)),
                     (600, 270, new Vector2(300, 75)), (480, 400, new Vector2(240, 140)) })
        {
            var camera = Preview.Fit(scene, width, height);
            Require(camera.WorldToScreen(ball.Position, width, height) == center &&
                camera.Zoom == 0.5f, $"Incorrect scene fit at {width} x {height}.");
        }

        var white = new TextureHandle(Guid.NewGuid(), 1);
        var image = new TextureHandle(white.Owner, 2);
        var textures = new Dictionary<string, TextureHandle>(StringComparer.OrdinalIgnoreCase);
        int uploads = 0;
        TextureHandle Upload(TextureData data)
        {
            data.Validate();
            uploads++;
            return image;
        }
        SpriteDraw[] Frame() => SceneSprites.BuildDrawList(doc.Workspace, scene, textures, white, Upload);
        var first = Frame();
        var goal = scene.Entities.Single(e => e.Id == "goal");
        Require(goal.Rigidbody?.BodyType == BodyType2D.Static && goal.BoxCollider?.IsTrigger == true,
            "The Ball Lab goal must be a static trigger.");
        Require(first.Length == 5 && first.Take(4).All(sprite => sprite.Texture == white) &&
            first[3].Position == goal.Position && first[^1].Texture == image && first[^1].Position == ball.Position, "Incorrect Ball Lab sprites.");
        Require(first.SequenceEqual(Frame()) && uploads == 1 && !doc.Dirty, "Preview changed or reloaded the scene.");
        var copy = ball.DeepClone();
        copy.Id = "second";
        copy.Position += new Vector2(20, 10);
        copy.RotationRadians = MathF.PI / 2;
        copy.Size = new(80, 20);
        scene.Entities.Add(copy);
        var frame = Frame();
        Require(frame.Length == first.Length + 1 && frame[^1].Position == copy.Position && frame[^1].Rotation == copy.RotationRadians &&
            uploads == 1, "Layer ties must preserve scene order and share the texture.");
        var edges = Preview.Outline(copy, white, 0.5f);
        Require(edges.Length == 4 && edges[0].Size.Y == 4 &&
            Vector2.Distance(edges[0].Position, copy.Position + new Vector2(10, 0)) < 0.001f,
            "Incorrect rotated selection outline.");
        copy.Enabled = false;
        Require(first.SequenceEqual(Frame()), "Disabled sprite was drawn.");
        Console.WriteLine("PASS T03: Scene fit, stable sprite order, PNG cache and selection outline (CPU checks).");
    }

    private static void CheckSpritePicking(string sample)
    {
        var doc = new EditorSession(sample);
        var scene = doc.Scene;
        var ball = scene.Entities.Single(e => e.Id == "ball");
        ball.Position = new(480, 150);
        foreach (int width in new[] { 480, 600 })
        {
            var camera = Preview.Fit(scene, width, 270);
            var world = camera.ScreenToWorld(new(width / 2, 75), width, 270);
            Require(Preview.Pick(scene, world) == ball, $"Missed ball at {width} x 270.");
        }
        Require(Preview.Pick(scene, new(480, 270)) is null, "Camera intercepted an empty click.");
        Require(Preview.Pick(scene, new(508, 150)) == ball && Preview.Pick(scene, new(509, 150)) is null,
            "Incorrect sprite edge.");
        Require(ball.Position == new Vector2(480, 150) && !doc.Dirty && !doc.CanUndo, "Picking modified the document.");

        var other = new Entity2D { Position = ball.Position, Size = new(80, 20), Sprite = new() };
        scene.Entities.Add(other);
        other.Sprite.Layer = ball.Sprite!.Layer;
        Require(Preview.Pick(scene, ball.Position) == other, "Later sprite lost a layer tie.");
        other.Sprite.Layer--;
        Require(Preview.Pick(scene, ball.Position) == ball, "Lower layer intercepted the click.");
        other.Sprite.Layer += 2;
        other.Enabled = false;
        Require(Preview.Pick(scene, ball.Position) == ball, "Disabled sprite intercepted the click.");
        other.Enabled = true;
        other.RotationRadians = MathF.PI / 2;
        Require(Preview.Pick(scene, ball.Position + new Vector2(0, 35)) == other &&
            Preview.Pick(scene, ball.Position + new Vector2(35, 0)) is null, "Rotated bounds mismatch.");
        Console.WriteLine("PASS T07: Picking after resize, empty space, edges, overlapping layers and rotation.");
    }

    private static void CheckCameraBinding(string sample)
    {
        var doc = new EditorSession(sample);
        var active = doc.Scene.ActiveCameraEntityId;
        doc.SelectedId = active;
        doc.Add(copy: true);
        var second = doc.Selected!;
        var original = EditorSession.Pose.Read(second);
        var free = new SceneView(new(665, 123), 2);
        Vector2 room = new(1920, 1080), panel = new(621, 489);
        var aligned = free.Align(room, doc.GameSize, panel);
        Require(aligned.Center == free.Center && Math.Abs(aligned.Zoom - 1) < .0001f &&
            aligned.Project(doc.GameSize, panel) == free.Project(room, panel), "Alignment changed the free view scale.");
        doc.SetCameraView(second, aligned);
        doc.History(false);
        Require(original == EditorSession.Pose.Read(second) && doc.Selected == second, "Align must undo in one step.");
        doc.History(true);
        Require(doc.Center(second) == aligned.Center && doc.Scene.ActiveCameraEntityId == active,
            "Viewing a second camera changed the game camera.");
        Console.WriteLine("PASS T08.3: Align at different room/window sizes, two cameras and one-step history.");
    }

    private static void CheckCameraEditing(string sample)
    {
        var doc = new EditorSession(sample);
        var camera = doc.Scene.Entities.Single(e => e.Id == doc.Scene.ActiveCameraEntityId);
        doc.SelectedId = camera.Id;
        camera.Camera!.Zoom = 1;
        var start = camera.Position;
        Vector2 press = start - new Vector2(0, 11);
        Require(CameraGuides.Pick(doc, press, 2) == camera && CameraGuides.Pick(doc, start, 2) == null,
            "Camera handle should leave the focus point clear.");
        var drag = new SceneDrag(doc, camera, press);
        drag.Move(press + Vector2.One);
        drag.End(false);
        Require(camera.Position == start && !doc.CanUndo, "Camera cancel changed history.");
        doc.Edit(camera.Name, start + Vector2.One, camera.Size, 1, 2);
        doc.History(false);
        Require(camera.Position == start && camera.Camera!.Zoom == 1, "Camera Undo lost lens or position.");
        doc.History(true);
        Require(camera.Position == start + Vector2.One && camera.Camera!.Zoom == 2, "Camera Redo failed.");
        var ball = doc.Scene.Entities.Single(e => e.Id == "ball");
        camera.Camera!.FollowEntityId = ball.Id;
        var move = new SceneDrag(doc, camera, ball.Position);
        move.Move(ball.Position + new Vector2(40, 20));
        move.End(true);
        Require(camera.Camera.FollowOffset == new Vector2(40, 20), "Follow lost authored offset.");
        doc.History(false);
        Require(doc.Center(camera) == ball.Position, "Camera undo changed the follow target.");
        var lens = CameraProjection.Fit(new(start, 2), doc.GameSize, new(800, 600));
        Require(Math.Abs(lens.Zoom - 2 * 800f / 960) < .001f, "Camera preview distorted the game.");
        Console.WriteLine("PASS T08.2: Camera picking, lens history, follow offset and projection.");
    }

    private static void CheckNavigation()
    {
        Vector2 room = new(960, 540), pixels = new(600, 270), pointer = new(185, 125);
        var initial = SceneView.Fit(room);
        var camera = initial.Project(room, pixels);
        var moved = initial.Pan(new(20, -40), camera.Zoom);
        Require(moved.Center == new Vector2(440, 350), "Pan ignored room scale.");
        var zoomed = moved.ZoomAt(1.25f, pointer - pixels / 2, camera.Zoom);
        var before = moved.Project(room, pixels).ScreenToWorld(pointer, 600, 270);
        var after = zoomed.Project(room, pixels).ScreenToWorld(pointer, 600, 270);
        Require(Vector2.Distance(before, after) < 0.001f, "Wheel zoom moved the cursor anchor.");
        var framed = SceneView.Frame(before, new(56, 56), room, pixels);
        Require(framed.Center == before && framed.Zoom == 4, "Selection frame failed.");
        Console.WriteLine("PASS T08.1: Pan, wheel anchor and frame selection.");
    }

    private static void CheckSceneDrag(string sample)
    {
        float low = 1, high = 1;
        for (int i = 0; i < 12; i++)
        {
            low = Preview.ZoomStep(low, zoomIn: false);
            high = Preview.ZoomStep(high, zoomIn: true);
        }
        Require(low == 0.25f && high == 4 && Preview.ZoomStep(1, false) == 0.8f, "Zoom limits or step changed.");
        foreach (float zoom in new[] { 1f, Preview.ZoomStep(1, true) })
        {
            var doc = new EditorSession(sample) { SelectedId = "ball" };
            var ball = doc.Selected!;
            var start = ball.Position = new Vector2(480, 150);
            var gameCamera = doc.Scene.Entities.Single(e => e.Id == doc.Scene.ActiveCameraEntityId);
            var originalCamera = (gameCamera.Position, gameCamera.Camera!.Zoom);
            var camera = Preview.Fit(doc.Scene, 960, 540, zoom);
            Require(camera.Zoom == zoom, "Fit ignored editor zoom.");
            Vector2 World(Vector2 pixel) => camera.ScreenToWorld(pixel, 960, 540);
            var press = camera.WorldToScreen(new(490, 154), 960, 540);
            var release = camera.WorldToScreen(new(530, 204), 960, 540);
            Require(Preview.Pick(doc.Scene, World(press)) == ball, "Offset press missed ball.");
            var click = new SceneDrag(doc, ball, World(press));
            click.Move(World(press));
            click.End(commit: true);
            Require(!doc.Dirty && !doc.CanUndo, "Click created a history entry.");
            var interrupted = new SceneDrag(doc, ball, World(press));
            interrupted.Move(World(release));
            doc.SelectedId = gameCamera.Id;
            interrupted.End(commit: true);
            Require(ball.Position == start && !doc.Dirty && !doc.CanUndo, "Selection change kept an unfinished move.");
            doc.SelectedId = ball.Id;

            var drag = new SceneDrag(doc, ball, World(press));
            for (int i = 1; i <= 50; i++)
                drag.Move(World(Vector2.Lerp(press, release, i / 50f)));
            var end = new Vector2(520, 200);
            Require(ball.Position == end && !doc.CanUndo && !doc.Dirty, "Drag lost offset or committed early.");
            drag.End(commit: true);
            drag.End(commit: true);
            Require(doc.Dirty && !drag.Move(Vector2.Zero) && ball.Position == end, "Ended drag still active.");
            doc.SelectedId = gameCamera.Id;
            doc.History(forward: false);
            Require(doc.Selected == ball && ball.Position == start && !doc.CanUndo, "Drag must undo in one step.");
            doc.History(forward: true);
            Require(ball.Position == end && !doc.CanRedo, "Redo lost endpoint.");
            doc.History(forward: false);
            var canceled = new SceneDrag(doc, ball, World(press));
            canceled.Move(World(new(-20, 80)));
            canceled.End(commit: false);
            Require(ball.Position == start && !doc.CanUndo && doc.CanRedo, "Cancel changed history.");
            var next = new SceneDrag(doc, ball, World(press));
            next.Move(World(press) + Vector2.UnitX);
            next.End(commit: true);
            Require(!doc.CanRedo && ball.Position == start + Vector2.UnitX, "New drag retained redo.");
            Require(originalCamera == (gameCamera.Position, gameCamera.Camera.Zoom), "Editor moved the game camera.");
            Console.WriteLine($"PASS T08 K02 at {zoom * 100}%: {start} -> {end}, Undo, Redo, cancel and branch.");
        }
    }

    private static void CheckHierarchy(string sample)
    {
        var doc = new EditorSession(sample);
        doc.Add(false);
        var rig = doc.Selected!;
        var start = rig.Position;
        doc.SelectedId = "ball";
        var ball = doc.Selected!;
        ball.Position = start + new Vector2(20, 0);
        doc.Reparent(rig);
        Require(ball.LocalPosition == new Vector2(20, 0), "Reparent lost world position.");
        doc.SelectedId = rig.Id;
        try { doc.Delete(); throw new Exception("Deleted a parent."); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("children")) { }
        doc.Edit("Rig", start, rig.Size, 1, angle: MathF.PI / 2, scale: 2);
        Require(Vector2.Distance(ball.Position, start + new Vector2(0, 40)) < .001f &&
            Preview.Pick(doc.Scene, ball.Position) == ball, "Transformed child cannot be picked.");
        doc.History(false);
        doc.History(false);
        Require(ball.Parent == null && doc.Selected == ball && ball.Position == start + new Vector2(20, 0), "Hierarchy undo.");
        doc.History(true);
        doc.History(true);
        Require(ball.Parent == rig && rig.LocalScale == 2, "Hierarchy redo.");
        doc.SelectedId = ball.Id;
        doc.Edit(ball.Name, new(30, 0), ball.Size, ball.CircleCollider!.Radius, local: true);
        Require(Vector2.Distance(ball.Position, start + new Vector2(0, 60)) < .001f, "Local Apply failed.");
        doc.Add(true);
        Require(doc.Selected!.Parent == rig && doc.Selected.Id != ball.Id, "Copy lost parent.");
        Console.WriteLine("PASS T20: Reparent, protected delete, picking, history, local Apply and copy.");
    }

    private static void CheckEntityEdits(string sample)
    {
        var doc = new EditorSession(sample);
        var camera = doc.Scene.Entities.Single(e => e.Id == doc.Scene.ActiveCameraEntityId);
        camera.Camera!.FollowEntityId = "ball";
        foreach (string id in new[] { camera.Id, "ball" })
        {
            doc.SelectedId = id;
            try
            {
                doc.Delete();
                throw new Exception("Deleted a camera or its target.");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("camera")) { }
            Require(doc.Selected?.Id == id && !doc.Dirty, "Rejected deletion changed the document.");
        }
        var ball = doc.Selected!;
        doc.Add(copy: true);
        var clone = doc.Selected!;
        Require(clone.Id != ball.Id && clone.Position == ball.Position + new Vector2(24) &&
            clone.Script?.TypeId == ball.Script!.TypeId && clone.Script != ball.Script && doc.Dirty, "Invalid duplicate.");
        clone.Script!.Properties.Clear();
        Require(ball.Script!.Properties.Count > 0, "Duplicate shares its script properties.");
        float radius = ball.CircleCollider!.Radius;
        clone.CircleCollider!.Radius++;
        Require(ball.CircleCollider.Radius == radius, "Duplicate shares its collider.");
        doc.Add(copy: false);
        var added = doc.Selected!;
        var start = doc.Scene.Size / 2;
        Require(added.Sprite != null && added.Position == start, "New sprite must start at room center.");
        doc.FinishMove(start);
        doc.History(false);
        Require(!doc.Scene.Entities.Contains(added) && doc.Selected == clone, "Zero movement recorded or Add did not undo.");
        doc.History(true);
        for (int i = 0; i < 50; i++) added.Position += Vector2.One;
        doc.FinishMove(start);
        doc.SelectedId = ball.Id;
        doc.History(forward: false);
        Require(doc.Selected == added && added.Position == start && doc.CanUndo && doc.CanRedo, "Undo failed.");
        doc.History(forward: true);
        Require(added.Position == start + new Vector2(50) && !doc.CanRedo, "Redo failed.");
        doc.History(forward: false);
        doc.Move(start + Vector2.UnitX);
        Require(!doc.CanRedo, "New movement retained redo.");
        doc.Delete();
        Require(!doc.CanUndo && !doc.CanRedo && doc.SelectedId == null && !doc.Scene.Entities.Contains(added)
            && doc.Scene.Entities.Contains(ball), "Deletion kept stale history or removed the wrong entity.");
        Console.WriteLine("PASS T08: Add, independent copy, protected delete and movement history.");
    }

    private static EditorSession CheckScenes(string source, string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (string relative in new[] { "project.engine2d.json", "Program.cs", "MyGame.csproj", "GameplayCheck.cs", "packages.lock.json" })
            File.Copy(Path.Combine(source, relative), Path.Combine(folder, relative));
        foreach (string part in new[] { "Scenes", "Scripts", "Assets" })
        {
            Directory.CreateDirectory(Path.Combine(folder, part));
            foreach (string file in Directory.GetFiles(Path.Combine(source, part)))
                File.Copy(file, Path.Combine(folder, part, Path.GetFileName(file)));
        }

        var menu = new EditorSession(folder);
        string menuText = File.ReadAllText(menu.CurrentScenePath);
        string manifest = File.ReadAllText(menu.Workspace.ManifestPath);
        var level = menu.OpenScene("level2");
        Require(menu.CurrentSceneId == "menu" && level.Scene.Name == "The Rift", "Unexpected scene.");
        level.SelectedId = "player";
        level.Move(new Vector2(215, 450));
        Require(level.Dirty && level.OpenScene("level1").SelectedId is null, "New scenes need independent selection.");
        try
        {
            level.OpenScene("missing");
            throw new InvalidOperationException("Unknown scene accepted.");
        }
        catch (KeyNotFoundException) { }
        Require(level.Dirty && level.Selected?.Position.X == 215, "Failed switch discarded edits.");
        var gameCamera = level.Scene.Entities.Single(e => e.Id == level.Scene.ActiveCameraEntityId);
        var shot = new SceneView(new(450, 275), 1.25f);
        level.SetCameraView(gameCamera, shot);
        level.Save();
        var reopened = menu.OpenScene("level2");
        var restored = reopened.Scene.Entities.Single(e => e.Id == gameCamera.Id);
        Require(reopened.Center(restored) == shot.Center && restored.Camera?.Zoom == shot.Zoom &&
            reopened.Scene.ActiveCameraEntityId == gameCamera.Id, "Save lost the camera or its framing.");
        Console.WriteLine("PASS T08.3: Saved and reopened camera position, lens and active ID.");
        Require(!level.Dirty && reopened.Scene.Entities.Single(e => e.Id == "player").Position.X == 215,
            "Saved changes missing from level 2.");
        Require(File.ReadAllText(menu.CurrentScenePath) == menuText &&
            File.ReadAllText(menu.Workspace.ManifestPath) == manifest, "Startup scene or manifest changed.");
        Console.WriteLine("PASS T06.3: Edit and save level 2 independently of the menu.");
        return level;
    }

    private static async Task CheckLaunchModes(string cli, EditorSession level)
    {
        // Replace only the temporary game's entry point. Execute the real process and session
        // with the same launch options as Run(), stopping before window creation.
        File.WriteAllText(Path.Combine(level.Workspace.RootDirectory, "Program.cs"), """
            using Engine2D.Runtime;
            var workspace = Engine2DWorkspace.Load(AppContext.BaseDirectory);
            if (args is ["--validate-content"]) return Engine2DGame.ValidateContent(workspace).IsValid ? 0 : 1;
            using var session = Engine2DGame.CreateSession(workspace, Engine2DGame.LaunchSceneId());
            var scene = session.RuntimeScene;
            var camera = scene.Entities.Single(e => e.Id == scene.ActiveCameraEntityId);
            File.WriteAllText("scene.txt", $"{scene.Name}/{camera.Position.X}/{camera.Parent?.Id}");
            return 0;
            """);
        level.SelectedId = "camera";
        level.Move(new Vector2(420, 270));
        level.Reparent(level.Scene.Entities.Single(e => e.Id == "player"));
        foreach (bool current in new[] { true, false })
        {
            var build = await PlayService.BuildForPlay(cli, level, current);
            var start = build.StartInfo;
            start.CreateNoWindow = true;
            using var child = Process.Start(start) ?? throw new InvalidOperationException("Launch failed.");
            await child.WaitForExitAsync();
            string result = File.ReadAllText(Path.Combine(start.WorkingDirectory, "scene.txt"));
            Require(child.ExitCode == 0 && result == (current ? "The Rift/420/player" : "Flight Deck/480/"),
                $"Incorrect play target or camera: {result}");
            Require(level.CurrentSceneId == "level2" && !level.Dirty, "Play changed the editor document.");
            Console.WriteLine($"PASS T06.4: {(current ? "Play Scene" : "Play Project")} launched {result}.");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static async Task CheckPlayback()
    {
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add(typeof(Tick).Assembly.Location);
        start.ArgumentList.Add("--playback-child");
        PlayService.ConfigurePlayback(start, IntPtr.Zero);
        using var child = Process.Start(start) ?? throw new InvalidOperationException("Cannot start the IPC check.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        async Task<string> Read(string prefix)
        {
            while (await child.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
                if (line.StartsWith(prefix, StringComparison.Ordinal)) return line[prefix.Length..];
            throw new InvalidOperationException(await child.StandardError.ReadToEndAsync(timeout.Token));
        }
        try
        {
            await Read("ENGINE2D running");
            await Read("tick ");
            child.StandardInput.WriteLine("pause");
            await Read("ENGINE2D paused");
            int before = int.Parse(await Read("tick "));
            Require(int.Parse(await Read("tick ")) == before, "Pause advanced the simulation.");
            child.StandardInput.WriteLine("step");
            await Read("ENGINE2D stepped");
            Require(int.Parse(await Read("tick ")) == before + 1, "Step must advance exactly one tick.");
            child.StandardInput.WriteLine("resume");
            await Read("ENGINE2D running");
            Require(int.Parse(await Read("tick ")) > before + 1, "Resume did not advance the simulation.");
            child.StandardInput.WriteLine("stop");
            await child.WaitForExitAsync(timeout.Token);
            Require(child.ExitCode == 0, "The player did not exit normally.");
            Console.WriteLine($"PASS T06.7: PID {child.Id} paused at {before}, stepped once, resumed and stopped.");
        }
        finally
        {
            if (!child.HasExited)
            {
                child.Kill();
                await child.WaitForExitAsync();
            }
        }
    }
}
