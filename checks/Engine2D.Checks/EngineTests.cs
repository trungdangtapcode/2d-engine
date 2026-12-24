using System.Numerics;
using System.Text.Json;
using Engine2D.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: DoNotParallelize]

[TestClass]
public sealed class EngineTests
{
    private string? directory;
    private string Scratch => directory ??= Directory.CreateTempSubdirectory("engine2d-checks-").FullName;

    [TestCleanup]
    public void Cleanup()
    {
        if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        directory = null;
    }

    [TestMethod]
    public void SceneSchemaSerializesComponentsAndActiveCamera()
    {
        Scene2D scene = TestScene();
        string path = Path.Combine(Scratch, "RoundTrip.scene.json");
        scene.Save(path);
        Scene2D loaded = Scene2D.Load(path);
        Check(loaded.SchemaVersion == 1, "schema version changed");
        Check(loaded.ActiveCameraEntityId == "camera", "active camera ID did not round trip");
        Check(loaded.Entities.Single(entity => entity.Id == "camera").Camera?.Zoom == 1.5f, "camera zoom did not round trip");
        Check(loaded.Entities.Single(entity => entity.Id == "body").Rigidbody?.BodyType == BodyType2D.Dynamic, "rigidbody type did not round trip");
        Check(loaded.Entities.Single(entity => entity.Id == "body").CircleCollider?.Radius == 12, "circle collider did not round trip");
        Check(loaded.Entities.Single(entity => entity.Id == "player").Script?.TypeId == "checks.player", "script attachment did not round trip");
    }

    [TestMethod]
    public void ExportedScriptPropertiesBindAndRejectInvalidValues()
    {
        IReadOnlyList<ScenePropertyDescriptor> properties = ScriptPropertyBinder.GetProperties(typeof(MoveScript));
        Check(properties.Any(property => property.Name == "speed" && property.DisplayName == "Move speed"), "inspector descriptor missing exported speed");
        var valid = new Dictionary<string, JsonElement>
        {
            ["speed"] = JsonDocument.Parse("240").RootElement.Clone()
        };
        Check(ScriptPropertyBinder.Validate(typeof(MoveScript), valid).Count == 0, "valid speed was rejected");
        MoveScript script = new();
        ScriptPropertyBinder.Apply(script, valid);
        Check(script.Speed == 240, $"bound speed should be 240, got {script.Speed}");

        var tooFast = new Dictionary<string, JsonElement>
        {
            ["speed"] = JsonDocument.Parse("901").RootElement.Clone()
        };
        Check(ScriptPropertyBinder.Validate(typeof(MoveScript), tooFast).Count > 0, "out-of-range value was accepted");
        var unknown = new Dictionary<string, JsonElement>
        {
            ["runShell"] = JsonDocument.Parse("true").RootElement.Clone()
        };
        Check(ScriptPropertyBinder.Validate(typeof(MoveScript), unknown).Count > 0, "unknown property was accepted");
        var wrongType = new Dictionary<string, JsonElement>
        {
            ["speed"] = JsonDocument.Parse("true").RootElement.Clone()
        };
        Check(ScriptPropertyBinder.Validate(typeof(MoveScript), wrongType).Count > 0, "a value with the wrong JSON type was accepted");
    }

    [TestMethod]
    public void HierarchyRoundTripsWorldTransformsAndRejectsInvalidParents()
    {
        var parent = new Entity2D { Id = "rig", Position = new(50, 50), RotationRadians = MathF.PI / 2, LocalScale = 2 };
        var child = new Entity2D { Id = "child", Position = new(50, 70), Size = new(5, 8) };
        var leaf = new Entity2D { Id = "leaf", Position = new(60, 70) };
        var scene = new Scene2D { Entities = [leaf, child, parent] };
        scene.Reparent(leaf, child);
        scene.Reparent(child, parent);
        Check(Vector2.Distance(child.LocalPosition, new(10, 0)) < .001f && child.LocalScale == .5f &&
            leaf.Position == new Vector2(60, 70) && leaf.RotationRadians == 0, "reparent changed world pose");
        try { scene.Reparent(parent, leaf); throw new Exception("cycle accepted"); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("cycle")) { }
        Check(parent.Parent == null && leaf.Parent == child, "cycle mutated the hierarchy");
        parent.LocalScale = 4;
        parent.RotationRadians = MathF.PI;
        parent.Position = new(100, 100);
        Check(Vector2.Distance(leaf.Position, new(60, 120)) < .001f &&
            child.WorldSize == new Vector2(10, 16), "ancestor transforms did not propagate");
        string file = Path.Combine(Scratch, "nested.scene.json");
        scene.Save(file);
        var loaded = Scene2D.Load(file);
        Check(loaded.Entities[0].Parent == loaded.Entities[1] && loaded.Entities[1].Parent == loaded.Entities[2] &&
            loaded.Entities[0].Position == leaf.Position, "forward parent IDs were lost");
        scene.Reparent(child, null);
        Check(child.ParentId == null && child.WorldScale == 2 && Vector2.Distance(leaf.Position, new(60, 120)) < .001f,
            "detaching changed the world transform");
        foreach (string invalid in new[] { "missing", "leaf" })
        {
            File.WriteAllText(file, File.ReadAllText(file).Replace("\"parentId\": \"rig\"", $"\"parentId\": \"{invalid}\""));
            try { Scene2D.Load(file); throw new Exception("invalid parent accepted"); }
            catch (InvalidDataException) { }
            loaded.Save(file);
        }
    }

    [TestMethod]
    public void ScaledBox2DCollidersCameraAndChildFollowSimulatedPose()
    {
        var rig = new Entity2D { Id = "rig" };
        var ball = new Entity2D { Id = "ball", Position = new(100, 50), Rigidbody = new(), CircleCollider = new() { Radius = 10 } };
        var marker = new Entity2D { Id = "marker", Position = new(100, 45) };
        var camera = new Entity2D { Id = "cam", Camera = new() { FollowEntityId = "marker" } };
        var floor = new Entity2D { Id = "floor", Position = new(100, 150), Rigidbody = new() { BodyType = BodyType2D.Static },
            BoxCollider = new() { Size = new Vector2(100, 20) } };
        var scene = new Scene2D { Entities = [camera, marker, ball, floor, rig], ActiveCameraEntityId = camera.Id };
        scene.Reparent(ball, rig);
        scene.Reparent(floor, rig);
        scene.Reparent(marker, ball);
        rig.LocalScale = 2;
        using var game = new GameSession2D(scene, new Dictionary<string, Func<IGameScript>>());
        for (int i = 0; i < 180; i++) game.Advance(1f / 60, new InputSnapshot());
        var items = game.RuntimeScene.Entities;
        Check(Math.Abs(items[2].Position.Y - 260) < 2, $"scaled floor or ball mismatch: {items[2].Position}");
        Check(items[0].Position == items[1].Position && Math.Abs(items[1].Position.Y - 250) < 2, "camera lost simulated child");
        Check(ball.Position.Y == 100 && items[2].Parent == items[4], "runtime leaked references to authored hierarchy");
    }

    [TestMethod]
    public void Box2DDynamicCircleReboundsFromStaticFloor()
    {
        Scene2D scene = new()
        {
            Physics = new PhysicsSettings2D { Gravity = new(0, 1200), PixelsPerMeter = 64, Substeps = 4 },
            Entities =
            [
                new Entity2D
                {
                    Id = "floor", Name = "Floor", Position = new(200, 300), Size = new(400, 24),
                    Rigidbody = new Rigidbody2D { BodyType = BodyType2D.Static },
                    BoxCollider = new BoxCollider2D { Friction = 0, Restitution = 1 }
                },
                new Entity2D
                {
                    Id = "ball", Name = "Ball", Position = new(200, 100), Size = new(24, 24),
                    Rigidbody = new Rigidbody2D { BodyType = BodyType2D.Dynamic },
                    CircleCollider = new CircleCollider2D { Radius = 12, Friction = 0, Restitution = 1 }
                }
            ]
        };

        using GameSession2D session = new(scene, new Dictionary<string, Func<IGameScript>>());
        Entity2D ball = session.RuntimeScene.Entities.Single(entity => entity.Id == "ball");
        float startingY = ball.Position.Y;
        bool rebounded = false;
        for (int frame = 0; frame < 120; frame++)
        {
            session.Advance(1f / 60, new InputSnapshot());
            if (ball.Position.Y > 250 && ball.Rigidbody!.LinearVelocity.Y < -80)
            {
                rebounded = true;
                break;
            }
        }
        Check(ball.Position.Y > startingY, "gravity did not move the dynamic circle downwards");
        Check(rebounded, "Box2D did not reverse the circle velocity after floor contact");
    }

    [TestMethod]
    public void Box2DReportsManifoldContactsAndSensorOverlaps()
    {
        PhysicsProbeScript.ContactEntityIds.Clear();
        PhysicsProbeScript.TriggerEntityIds.Clear();
        Scene2D scene = new()
        {
            Physics = new PhysicsSettings2D { Gravity = Vector2.Zero, PixelsPerMeter = 64, Substeps = 4 },
            Entities =
            [
                new Entity2D
                {
                    Id = "floor", Name = "Floor", Position = new(180, 280), Size = new(400, 30),
                    Rigidbody = new Rigidbody2D { BodyType = BodyType2D.Static },
                    BoxCollider = new BoxCollider2D { Friction = 0 }
                },
                new Entity2D
                {
                    Id = "sensor", Name = "Pickup", Position = new(180, 255), Size = new(60, 60),
                    Rigidbody = new Rigidbody2D { BodyType = BodyType2D.Static },
                    BoxCollider = new BoxCollider2D { IsTrigger = true },
                    Script = new ScriptComponent { TypeId = "checks.physics-probe" }
                },
                new Entity2D
                {
                    Id = "ball", Name = "Ball", Position = new(180, 255), Size = new(24, 24),
                    Rigidbody = new Rigidbody2D { BodyType = BodyType2D.Dynamic, GravityScale = 0 },
                    CircleCollider = new CircleCollider2D { Radius = 12 },
                    Script = new ScriptComponent { TypeId = "checks.physics-probe" }
                }
            ]
        };
        var factories = new Dictionary<string, Func<IGameScript>>
        {
            ["checks.physics-probe"] = static () => new PhysicsProbeScript()
        };
        using GameSession2D session = new(scene, factories);
        for (int frame = 0; frame < 4; frame++) session.Advance(1f / 60, new InputSnapshot());
        Check(PhysicsProbeScript.ContactEntityIds.Contains("floor"), "Box2D contact query did not report the static floor");
        Check(PhysicsProbeScript.TriggerEntityIds.Contains("ball"), "Box2D sensor query did not report the overlapping dynamic entity");
    }

    [TestMethod]
    public void PlaySessionClonesAndRestoresAuthoredScene()
    {
        Scene2D authored = TestScene();
        Vector2 originalPosition = authored.Entities.Single(entity => entity.Id == "player").Position;
        using GameSession2D session = new(authored, ScriptRegistry.FromAssembly(typeof(MoveScript).Assembly).Factories);
        session.Advance(1f / 60, new InputSnapshot([GameKey2D.Right]));
        Entity2D runtimePlayer = session.RuntimeScene.Entities.Single(entity => entity.Id == "player");
        Check(runtimePlayer.Position.X > originalPosition.X, "script did not move runtime player");
        Check(authored.Entities.Single(entity => entity.Id == "player").Position == originalPosition, "Play modified the authored scene");
        session.Reset();
        Check(session.RuntimeScene.Entities.Single(entity => entity.Id == "player").Position == originalPosition, "Reset did not restore the authored scene");
    }

    [TestMethod]
    public void CameraEntityFollowsItsTargetAfterFixedUpdate()
    {
        Scene2D scene = TestScene();
        using GameSession2D session = new(scene, ScriptRegistry.FromAssembly(typeof(MoveScript).Assembly).Factories);
        session.Advance(1f / 60, new InputSnapshot([GameKey2D.Right]));
        Entity2D player = session.RuntimeScene.Entities.Single(entity => entity.Id == "player");
        Entity2D camera = session.RuntimeScene.Entities.Single(entity => entity.Id == "camera");
        Check(player.Position.X > 100, "test player did not move");
        Check(camera.Position == player.Position + camera.Camera!.FollowOffset, "camera entity did not follow its target");
    }

    [TestMethod]
    public void SceneScriptsBindEnterUpdateAndExitAcrossRestartAndChanges()
    {
        var scene = new Scene2D { Name = "A", Script = new() { TypeId = "checks.round" } };
        scene.Script.Properties["score"] = JsonSerializer.SerializeToElement(7);
        string path = Path.Combine(Scratch, "round.scene.json");
        scene.Save(path);
        var loaded = Scene2D.Load(path);
        var scripts = ScriptRegistry.FromAssembly(typeof(RoundScript).Assembly);
        RoundScript.Events.Clear();
        using (var session = new GameSession2D(loaded, scripts)
        {
            SceneLoader = id => id == "next" ? new Scene2D { Name = "B", Script = new() { TypeId = "checks.round" } }
                : throw new InvalidOperationException(id)
        })
        {
            Check(RoundScript.Events.Count == 0, "Construction must not run gameplay.");
            session.StepOnce(new InputSnapshot());
            session.StepOnce(new InputSnapshot([GameKey2D.R]));
            session.StepOnce(new InputSnapshot([GameKey2D.Enter]));
            session.StepOnce(new InputSnapshot());
            Check(loaded.Entities.Count == 0 && session.RuntimeScene.Entities.Count == 1, "Scene edits leaked into the authored scene.");
        }
        Check(string.Join(" ", RoundScript.Events) == "A+ 7 8 A- A+ 7 A- B+ 0 B-", "Incorrect scene lifecycle or property reset.");
        loaded.Script!.TypeId = "checks.player";
        try
        {
            using var wrong = new GameSession2D(loaded, scripts);
            throw new Exception("An entity script was allowed on a scene.");
        }
        catch (InvalidOperationException error) when (error.Message.Contains("checks.player")) { }
        loaded.Script.TypeId = " ";
        Check(loaded.Validate().Count > 0, "Empty scene script ID accepted.");
    }

    [TestMethod]
    public void ScriptStatusIsSessionLocalAndClearsOnRestartAndTransition()
    {
        var scene = new Scene2D { Entities = [new Entity2D { Id = "notice", Script = new() { TypeId = "notice" } }] };
        var scripts = new Dictionary<string, Func<IGameScript>> { ["notice"] = () => new NoticeScript() };
        using var game = new GameSession2D(scene, scripts) { SceneLoader = _ => new Scene2D() };
        using var other = new GameSession2D(scene, scripts);
        void Step(params GameKey2D[] keys) => game.StepOnce(new InputSnapshot(keys));

        Step(GameKey2D.A);
        Step();
        Check(game.StatusText == "New round" && other.StatusText is null, "Status must persist in the writing session only.");
        Step(GameKey2D.C);
        Check(game.StatusText is null, "Explicit clear failed.");
        Step(GameKey2D.A, GameKey2D.R);
        Check(game.StatusText is null, "Restart kept the previous status.");
        Step(GameKey2D.A, GameKey2D.Enter);
        Check(game.StatusText is null && game.RuntimeScene.Entities.Count == 0, "Scene change kept the previous status.");
    }

    [TestMethod]
    public void ScriptLifecycleRunsStartUpdateAndStop()
    {
        LifecycleScript.Starts = 0;
        LifecycleScript.Updates = 0;
        LifecycleScript.Stops = 0;
        Scene2D scene = new()
        {
            Entities = [new Entity2D { Id = "logic", Name = "Logic", Script = new ScriptComponent { TypeId = "checks.lifecycle" } }]
        };
        var factories = new Dictionary<string, Func<IGameScript>> { ["checks.lifecycle"] = static () => new LifecycleScript() };
        using GameSession2D session = new(scene, factories);
        session.Advance(1f / 60, new InputSnapshot());
        session.Advance(1f / 60, new InputSnapshot());
        Check(LifecycleScript.Starts == 1, $"OnStart should run once, got {LifecycleScript.Starts}");
        Check(LifecycleScript.Updates == 2, $"OnUpdate should run twice, got {LifecycleScript.Updates}");
        session.Reset();
        Check(LifecycleScript.Stops == 1, $"OnStop should run during reset, got {LifecycleScript.Stops}");
    }

    private static Scene2D TestScene()
    {
        JsonElement speed = JsonDocument.Parse("240").RootElement.Clone();
        return new Scene2D
        {
            Name = "Engine2D Checks",
            Size = new(640, 360),
            ActiveCameraEntityId = "camera",
            Physics = new PhysicsSettings2D { Gravity = Vector2.Zero },
            Entities =
            [
                new Entity2D
                {
                    Id = "camera", Name = "Camera", Position = new(320, 180),
                    Camera = new Camera2D { Zoom = 1.5f, FollowEntityId = "player", FollowOffset = new(4, 5) }
                },
                new Entity2D
                {
                    Id = "player", Name = "Player", Position = new(100, 100), Size = new(24, 24),
                    Script = new ScriptComponent { TypeId = "checks.player", Properties = new(StringComparer.Ordinal) { ["speed"] = speed } }
                },
                new Entity2D
                {
                    Id = "body", Name = "Body", Position = new(200, 120), Size = new(24, 24),
                    Rigidbody = new Rigidbody2D { BodyType = BodyType2D.Dynamic, GravityScale = 0 },
                    CircleCollider = new CircleCollider2D { Radius = 12 }
                }
            ]
        };
    }

    [TestMethod]
    public void RestartPreservesKeyboardEdgesAndFixedStep()
    {
        RestartScript.Starts = 0;
        Scene2D scene = new()
        {
            Entities = [new Entity2D { Id = "actor", Script = new ScriptComponent { TypeId = "restart" } }]
        };
        using var session = new GameSession2D(scene, new Dictionary<string, Func<IGameScript>> { ["restart"] = () => new RestartScript() });
        float step = session.FixedStepSeconds;
        session.Advance(step, new InputSnapshot());
        session.Advance(step, new InputSnapshot([GameKey2D.R]));
        session.Advance(step, new InputSnapshot([GameKey2D.R]));
        Check(RestartScript.Starts == 2, "a fresh script must start on the next fixed step");
        session.Advance(step, new InputSnapshot([GameKey2D.R]));
        Check(RestartScript.Starts == 2, "holding R should not continuously restart the scene");
    }

    [TestMethod]
    public void SceneChangesReplaceRestartPointAndPreserveHeldInput()
    {
        Scene2D menu = new()
        {
            Name = "Menu",
            Entities = [new Entity2D { Id = "controller", Script = new ScriptComponent { TypeId = "route" } }]
        };
        var level = menu.DeepClone();
        level.Name = "Level";
        level.Physics.FixedStepSeconds = 1f / 30;
        int loads = 0;
        using var session = new GameSession2D(menu, new Dictionary<string, Func<IGameScript>> { ["route"] = () => new RouteScript() })
        {
            SceneLoader = id =>
            {
                Check(id == "level", "the loader must receive the requested ID");
                loads++;
                return level;
            }
        };
        var held = new InputSnapshot([GameKey2D.Enter]);
        session.Advance(session.FixedStepSeconds, held);
        Check(session.RuntimeScene.Name == "Level" && session.FixedStepSeconds == level.Physics.FixedStepSeconds,
            "switching must adopt the destination scene and simulation rate");
        session.Advance(session.FixedStepSeconds, held);
        Check(loads == 1, "holding Enter must not trigger another transition");
        session.RuntimeScene.Entities[0].Name = "Runtime change";
        session.Reset();
        Check(session.RuntimeScene.Name == "Level" && session.RuntimeScene.Entities[0].Name != "Runtime change"
            && level.Entities[0].Name != "Runtime change", "restart must restore the destination from an isolated copy");
    }

    [TestMethod]
    public void PointerCoordinatesAndButtonEdgesSurviveFixedStepSampling()
    {
        PointerProbeScript.Samples.Clear();
        Scene2D scene = new()
        {
            Entities = [new Entity2D { Id = "pointer-probe", Script = new ScriptComponent { TypeId = "checks.pointer-probe" } }]
        };
        var factories = new Dictionary<string, Func<IGameScript>>
        {
            ["checks.pointer-probe"] = static () => new PointerProbeScript()
        };
        using var session = new GameSession2D(scene, factories);
        float step = session.FixedStepSeconds;
        Vector2 viewport = new(120, 80);
        Vector2 world = new(850, 425);
        PointerSnapshot2D pressed = new(viewport, world, PointerButton2D.Left, PointerButton2D.Left);

        // A quick click remains queued if a rendered frame does not advance simulation.
        session.Advance(step * 0.5f, new InputSnapshot(pointer: pressed));
        Check(PointerProbeScript.Samples.Count == 0, "a sub-step frame unexpectedly ran script updates");
        session.Advance(step * 2, new InputSnapshot(pointer: pressed));
        Check(PointerProbeScript.Samples.Count == 2, "two fixed steps should run after the queued pointer press");
        PointerSnapshot2D first = PointerProbeScript.Samples[0];
        PointerSnapshot2D second = PointerProbeScript.Samples[1];
        Check(first.IsInsideViewport && first.ViewportPosition == viewport && first.WorldPosition == world,
            "viewport/world pointer coordinates were not delivered to the script");
        Check(first.IsDown(PointerButton2D.Left) && first.WasPressed(PointerButton2D.Left),
            "held/pressed left-button state was not delivered on the first fixed step");
        Check(second.IsDown(PointerButton2D.Left) && !second.WasPressed(PointerButton2D.Left),
            "a pointer press edge repeated across catch-up fixed steps");

        // A release can arrive after the cursor leaves the room, so coordinates stay absent.
        PointerSnapshot2D releaseOutside = new(null, null, PointerButton2D.None,
            PointerButton2D.None, PointerButton2D.Left);
        session.Advance(step * 2, new InputSnapshot(pointer: releaseOutside));
        Check(PointerProbeScript.Samples.Count == 4, "release catch-up did not run two fixed steps");
        Check(!PointerProbeScript.Samples[2].IsInsideViewport && PointerProbeScript.Samples[2].WasReleased(PointerButton2D.Left),
            "release outside the viewport lost its edge or fabricated coordinates");
        Check(!PointerProbeScript.Samples[3].WasReleased(PointerButton2D.Left), "release edge repeated across fixed steps");

        // Explicit edge flags preserve a click that began and ended between samples.
        PointerSnapshot2D click = new(viewport, world, PointerButton2D.None,
            PointerButton2D.Left, PointerButton2D.Left);
        session.Advance(step, new InputSnapshot(pointer: click));
        PointerSnapshot2D clickSample = PointerProbeScript.Samples[4];
        Check(!clickSample.IsDown(PointerButton2D.Left) && clickSample.WasPressed(PointerButton2D.Left) &&
              clickSample.WasReleased(PointerButton2D.Left), "same-frame down/up click edges were lost");

        // Missing/outside coordinates remain nullable and do not synthesize button edges.
        session.Advance(step, new InputSnapshot(pointer: default));
        PointerSnapshot2D outside = PointerProbeScript.Samples[5];
        Check(!outside.IsInsideViewport && outside.ViewportPosition is null && outside.WorldPosition is null,
            "default/outside pointer unexpectedly had viewport or room coordinates");
        Check(outside.ButtonsDown == PointerButton2D.None && !outside.WasPressed(PointerButton2D.Left) &&
              !outside.WasReleased(PointerButton2D.Left), "default/outside pointer reported a false button edge");
    }

    [TestMethod]
    public void NamedInputActionsSupportProjectDefinedBindings()
    {
        InputActionProbeScript.Samples.Clear();
        Scene2D scene = new()
        {
            Entities = [new Entity2D { Id = "action-probe", Script = new ScriptComponent { TypeId = "checks.action-probe" } }]
        };
        var factories = new Dictionary<string, Func<IGameScript>>
        {
            ["checks.action-probe"] = static () => new InputActionProbeScript()
        };
        var map = new InputActionMap2D(new Dictionary<string, InputActionBinding2D>(StringComparer.Ordinal)
        {
            ["move"] = new() { Keys = [GameKey2D.A, GameKey2D.J] },
            ["interact"] = new() { Keys = [GameKey2D.K] },
            ["fire"] = new() { PointerButtons = [PointerButton2D.Right] }
        });
        using var session = new GameSession2D(scene, factories, inputActions: map);
        float step = session.FixedStepSeconds;

        // Either configured key activates the action. Adding the alternate key or
        // handing control from A to J must not produce another press/release edge.
        session.Advance(step, new InputSnapshot([GameKey2D.A]));
        session.Advance(step, new InputSnapshot([GameKey2D.A, GameKey2D.J]));
        session.Advance(step, new InputSnapshot([GameKey2D.J]));
        session.Advance(step, new InputSnapshot());
        Check(InputActionProbeScript.Samples.Count == 4, "keyboard action did not update on each fixed step");
        InputActionSample2D[] keyboard = InputActionProbeScript.Samples.Take(4).ToArray();
        Check(keyboard[0].Down && keyboard[0].Pressed && !keyboard[0].Released,
            "the first alternate key did not produce a down/pressed action state");
        Check(keyboard[1].Down && !keyboard[1].Pressed && !keyboard[1].Released,
            "pressing a second alternate key produced a duplicate edge");
        Check(keyboard[2].Down && !keyboard[2].Pressed && !keyboard[2].Released,
            "switching from A to J produced a spurious action edge");
        Check(!keyboard[3].Down && !keyboard[3].Pressed && keyboard[3].Released,
            "releasing the final alternate key did not produce one release edge");

        // Both transitions arrive before the next fixed simulation step. They are
        // queued so scripts can react to a short tap even when no frame ran between.
        session.Advance(step * .25f, new InputSnapshot([GameKey2D.J]));
        session.Advance(step * .25f, new InputSnapshot());
        session.Advance(step * .5f, new InputSnapshot());
        InputActionSample2D quickTap = InputActionProbeScript.Samples[4];
        Check(!quickTap.Down && quickTap.Pressed && quickTap.Released,
            "a key press and release received before a fixed step were not both preserved");

        PointerSnapshot2D mouseDown = new(new(10, 20), new(30, 40), PointerButton2D.Right,
            PointerButton2D.Right);
        session.Advance(step, new InputSnapshot(pointer: mouseDown));
        InputActionSample2D mousePressed = InputActionProbeScript.Samples[5];
        Check(mousePressed.FireDown && mousePressed.FirePressed && !mousePressed.FireReleased,
            "the pointer action did not report its down/pressed state");

        PointerSnapshot2D mouseUp = new(new(10, 20), new(30, 40), PointerButton2D.None,
            PointerButton2D.None, PointerButton2D.Right);
        session.Advance(step, new InputSnapshot(pointer: mouseUp));
        InputActionSample2D mouseReleased = InputActionProbeScript.Samples[6];
        Check(!mouseReleased.FireDown && !mouseReleased.FirePressed && mouseReleased.FireReleased,
            "the pointer action did not report its release after being held");

        // A click can begin and end between input samples, with both edges explicit.
        PointerSnapshot2D click = new(new(10, 20), new(30, 40), PointerButton2D.None,
            PointerButton2D.Right, PointerButton2D.Right);
        session.Advance(step, new InputSnapshot(pointer: click));
        InputActionSample2D mouseClick = InputActionProbeScript.Samples[7];
        Check(!mouseClick.FireDown && mouseClick.FirePressed && mouseClick.FireReleased,
            "same-sample pointer press/release edges were not preserved");

        InputActionSample2D legacy = keyboard[0];
        Check(legacy.LegacyDown && legacy.LegacyPressed,
            "adding named actions broke the existing physical-key input API");
        Check(!legacy.MissingActionDown && !legacy.MissingActionPressed && !legacy.MissingActionReleased,
            "an unknown action ID should report false for each query");

        bool rejectedEmptyBinding = false;
        try
        {
            _ = new InputActionMap2D(new Dictionary<string, InputActionBinding2D>
            {
                ["unbound"] = new()
            });
        }
        catch (ArgumentException) { rejectedEmptyBinding = true; }
        Check(rejectedEmptyBinding, "an action with no key or pointer bindings was accepted");
    }

    [TestMethod]
    public void RuntimeActionRebindingBaselinesHeldControlsAndDiscardsStaleEdges()
    {
        ContextRebindProbeScript.Samples.Clear();
        ContextRebindProbeScript.ReplacementMap = ActionMap("move", GameKey2D.J);
        ContextRebindProbeScript.RebindOnFirstUpdate = false;
        Scene2D scene = new()
        {
            Entities = [new Entity2D { Id = "rebind-probe", Script = new ScriptComponent { TypeId = "checks.context-rebind" } }]
        };
        var factories = new Dictionary<string, Func<IGameScript>>
        {
            ["checks.context-rebind"] = static () => new ContextRebindProbeScript()
        };

        // An old-map press collected during a render interval with no fixed step
        // is stale after rebinding and must not be delivered to the next script tick.
        using (var pendingSession = new GameSession2D(scene, factories, ActionMap("legacy-move", GameKey2D.A)))
        {
            float pendingStep = pendingSession.FixedStepSeconds;
            pendingSession.Advance(pendingStep * .25f, new InputSnapshot([GameKey2D.A]));
            pendingSession.SetInputActionMap(ActionMap("move", GameKey2D.J));
            pendingSession.Advance(pendingStep * .75f, new InputSnapshot([GameKey2D.A]));
            ContextRebindSample afterPendingRebind = ContextRebindProbeScript.Samples.Single();
            Check(!afterPendingRebind.LegacyDown && !afterPendingRebind.LegacyPressed && !afterPendingRebind.LegacyReleased &&
                  !afterPendingRebind.NewDown && !afterPendingRebind.NewPressed && !afterPendingRebind.NewReleased,
                "an old map action edge was delivered after SetInputActionMap");
        }

        ContextRebindProbeScript.Samples.Clear();
        ContextRebindProbeScript.RebindOnFirstUpdate = true;
        using var session = new GameSession2D(scene, factories, ActionMap("legacy-move", GameKey2D.A));
        float step = session.FixedStepSeconds;

        // Rebinding from inside a running script uses the same runtime session. The
        // old action is visible for the current callback, then the new map is active.
        session.Advance(step, new InputSnapshot([GameKey2D.A]));
        var initial = ContextRebindProbeScript.Samples.Single();
        Check(initial.LegacyDown && initial.LegacyPressed,
            "the active map was not visible to the script before its rebind");
        Check(!initial.NewDown && !initial.NewPressed,
            "the replacement map took effect before SetInputActionMap was called");

        // The replacement key was up when rebinding. Holding the old key must no
        // longer activate the action, and must not leak its pending press edge.
        session.Advance(step, new InputSnapshot([GameKey2D.A]));
        var oldBindingRemoved = ContextRebindProbeScript.Samples[^1];
        Check(!oldBindingRemoved.LegacyDown && !oldBindingRemoved.LegacyPressed && !oldBindingRemoved.LegacyReleased &&
              !oldBindingRemoved.NewDown && !oldBindingRemoved.NewPressed && !oldBindingRemoved.NewReleased,
            "the old binding or its queued edge survived the map replacement");

        session.Advance(step, new InputSnapshot([GameKey2D.J]));
        var newBindingPressed = ContextRebindProbeScript.Samples[^1];
        Check(newBindingPressed.NewDown && newBindingPressed.NewPressed && !newBindingPressed.NewReleased,
            "the replacement binding did not report its first physical press");

        // Session-level rebind while the new key is already down must baseline the
        // action state: held is true on the next simulation update, but pressed is not.
        session.Advance(step * .25f, new InputSnapshot([GameKey2D.J, GameKey2D.K]));
        session.SetInputActionMap(ActionMap("move", GameKey2D.K));
        session.Advance(step * .75f, new InputSnapshot([GameKey2D.J, GameKey2D.K]));
        var newlyBoundHeld = ContextRebindProbeScript.Samples[^1];
        Check(newlyBoundHeld.NewDown && !newlyBoundHeld.NewPressed && !newlyBoundHeld.NewReleased,
            "a control already held at rebind time synthesized an action edge");

        session.Advance(step, new InputSnapshot());
        var released = ContextRebindProbeScript.Samples[^1];
        Check(!released.NewDown && !released.NewPressed && released.NewReleased,
            "the newly bound action did not release after the held key was released");

        using var singleActionSession = new GameSession2D(scene, factories, new InputActionMap2D(
            new Dictionary<string, InputActionBinding2D>
            {
                ["legacy-move"] = new() { Keys = [GameKey2D.A] },
                ["move"] = new() { Keys = [GameKey2D.J] }
            }));
        step = singleActionSession.FixedStepSeconds;
        singleActionSession.Advance(step * .5f, new InputSnapshot([GameKey2D.A, GameKey2D.J, GameKey2D.K]));
        singleActionSession.RebindInputAction("move", new() { Keys = [GameKey2D.K] });
        singleActionSession.Advance(step * .5f, new InputSnapshot([GameKey2D.A, GameKey2D.J, GameKey2D.K]));
        var singleAction = ContextRebindProbeScript.Samples[^1];
        Check(singleAction.LegacyDown && singleAction.LegacyPressed &&
              singleAction.NewDown && !singleAction.NewPressed && !singleAction.NewReleased,
            "a single-action rebind changed another binding's pending press or synthesized its own");
    }

    [TestMethod]
    public void RawVirtualKeysSupportOemF5NumpadTapsAndValidation()
    {
        // OEM_5 (backslash on a US layout) is VK 0xDC. The binding uses the VK
        // reported by the host regardless of the text produced by the key.
        InputActionMap2D oemMap = VirtualKeyActionMap("physical", 220);
        InputSnapshot oemDown = new([], default, [220]);
        Check(oemDown.IsVirtualKeyDown(220) && !oemDown.WasVirtualKeyPressed(220) &&
              !oemDown.WasVirtualKeyReleased(220),
            "a held raw virtual key reported incorrect snapshot state");

        RawInputProbeScript.Samples.Clear();
        Scene2D scene = new()
        {
            Entities = [new Entity2D { Id = "raw-input-probe", Script = new ScriptComponent { TypeId = "checks.raw-input" } }]
        };
        var factories = new Dictionary<string, Func<IGameScript>>
        {
            ["checks.raw-input"] = static () => new RawInputProbeScript()
        };
        using var session = new GameSession2D(scene, factories, oemMap);
        float step = session.FixedStepSeconds;

        // A tap entirely between fixed updates remains queued with both edges.
        session.Advance(step * .25f, new InputSnapshot([], default, [220]));
        session.Advance(step * .25f, new InputSnapshot([], default, []));
        session.Advance(step * .5f, new InputSnapshot([], default, []));
        RawInputSample tap = RawInputProbeScript.Samples.Single();
        Check(!tap.Down && tap.Pressed && tap.Released &&
              !tap.OemDown && tap.OemPressed && tap.OemReleased,
            "a short raw-key tap lost held or press/release edge semantics");

        // Rebind to F5 while F5 and Numpad1 are held. Numpad1 (VK 0x61) works as
        // a distinct physical key, and the new map observes F5 (VK 0x74) as held
        // without inventing a press at the instant the map changes.
        session.SetInputActionMap(VirtualKeyActionMap("physical", 97));
        session.Advance(step, new InputSnapshot([], default, [97]));
        RawInputSample numpad = RawInputProbeScript.Samples[^1];
        Check(numpad.Down && numpad.Pressed && numpad.NumpadDown && numpad.NumpadPressed,
            "Numpad1 VK 97 did not trigger the configured action");

        session.Advance(step * .25f, new InputSnapshot([], default, [97, 116]));
        session.SetInputActionMap(VirtualKeyActionMap("physical", 116));
        session.Advance(step * .75f, new InputSnapshot([], default, [97, 116]));
        RawInputSample f5Held = RawInputProbeScript.Samples[^1];
        Check(f5Held.Down && !f5Held.Pressed && !f5Held.Released,
            "rebinding to an already held F5 VK 116 synthesized an edge");
        Check(f5Held.F5Down && f5Held.F5Pressed && !f5Held.F5Released,
            "rebinding discarded the real raw F5 press still queued for the next step");

        session.Advance(step, new InputSnapshot([], default, [97, 116]));
        RawInputSample f5StillHeld = RawInputProbeScript.Samples[^1];
        Check(f5StillHeld.Down && !f5StillHeld.Pressed && f5StillHeld.F5Down && !f5StillHeld.F5Pressed,
            "holding F5 repeated the action or raw press");

        session.Advance(step, new InputSnapshot([], default, []));
        RawInputSample f5Released = RawInputProbeScript.Samples[^1];
        Check(!f5Released.Down && !f5Released.Pressed && f5Released.Released &&
              !f5Released.F5Down && !f5Released.F5Pressed && f5Released.F5Released,
            "F5 VK 116 did not report its release through both APIs");

        foreach (int invalid in new[] { -1, 0, 255, 256 })
        {
            bool snapshotRejected = false;
            try { _ = new InputSnapshot([], default, [invalid]); }
            catch (ArgumentOutOfRangeException) { snapshotRejected = true; }
            Check(snapshotRejected, $"out-of-range virtual key {invalid} was accepted by InputSnapshot");

            bool bindingRejected = false;
            try { _ = VirtualKeyActionMap("invalid", invalid); }
            catch (ArgumentException) { bindingRejected = true; }
            Check(bindingRejected, $"out-of-range virtual key {invalid} was accepted by an action binding");
        }
    }

    private static InputActionMap2D ActionMap(string action, GameKey2D key) =>
        new(new Dictionary<string, InputActionBinding2D>(StringComparer.Ordinal)
        {
            [action] = new() { Keys = [key] }
        });

    private static InputActionMap2D VirtualKeyActionMap(string action, int virtualKey) =>
        new(new Dictionary<string, InputActionBinding2D>(StringComparer.Ordinal)
        {
            [action] = new() { VirtualKeys = [virtualKey] }
        });

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

[GameScript("checks.round")]
public sealed class RoundScript : ISceneScript
{
    public static readonly List<string> Events = [];
    [SceneProperty] public int Score { get; set; }
    public void OnEnter(SceneContext context)
    {
        Events.Add(context.Scene.Name + "+");
        context.CreateEntity("Scoreboard");
    }
    public void OnUpdate(SceneContext context, float deltaTime)
    {
        Events.Add((Score++).ToString());
        if (context.Input.WasPressed(GameKey2D.R)) context.RequestRestart();
        if (context.Input.WasPressed(GameKey2D.Enter)) context.RequestScene("next");
    }
    public void OnExit(SceneContext context) => Events.Add(context.Scene.Name + "-");
}

public sealed class NoticeScript : IGameScript
{
    public void OnUpdate(GameContext context, float deltaTime)
    {
        if (context.Input.IsDown(GameKey2D.A)) context.SetStatusText("New\r\nround");
        if (context.Input.IsDown(GameKey2D.C)) context.SetStatusText(null);
        if (context.Input.IsDown(GameKey2D.R)) context.RequestRestart();
        if (context.Input.IsDown(GameKey2D.Enter)) context.RequestScene("next");
    }
}

public sealed class RouteScript : IGameScript
{
    public void OnUpdate(GameContext context, float deltaTime)
    {
        if (context.Input.WasPressed(GameKey2D.Enter)) context.RequestScene("level");
    }
}

public sealed class RestartScript : IGameScript
{
    public static int Starts { get; set; }

    public void OnStart(GameContext context) => Starts++;

    public void OnUpdate(GameContext context, float deltaTime)
    {
        if (context.Input.WasPressed(GameKey2D.R)) context.RequestRestart();
    }
}

[GameScript("checks.player")]
public sealed class MoveScript : IGameScript
{
    [SceneProperty(DisplayName = "Move speed", Min = 0, Max = 900)]
    public float Speed { get; set; } = 120;

    public void OnUpdate(GameContext context, float deltaTime)
    {
        if (context.Input.IsDown(GameKey2D.Right))
            context.Entity.Position += new Vector2(Speed * deltaTime, 0);
    }
}

[GameScript("checks.lifecycle")]
public sealed class LifecycleScript : IGameScript
{
    public static int Starts;
    public static int Updates;
    public static int Stops;
    public void OnStart(GameContext context) => Starts++;
    public void OnUpdate(GameContext context, float deltaTime) => Updates++;
    public void OnStop(GameContext context) => Stops++;
}

public sealed class PointerProbeScript : IGameScript
{
    public static List<PointerSnapshot2D> Samples { get; } = [];

    public void OnUpdate(GameContext context, float deltaTime) => Samples.Add(context.Input.Pointer);
}

public readonly record struct InputActionSample2D(
    bool Down, bool Pressed, bool Released,
    bool FireDown, bool FirePressed, bool FireReleased,
    bool LegacyDown, bool LegacyPressed,
    bool MissingActionDown, bool MissingActionPressed, bool MissingActionReleased);

public sealed class InputActionProbeScript : IGameScript
{
    public static List<InputActionSample2D> Samples { get; } = [];

    public void OnUpdate(GameContext context, float deltaTime)
    {
        InputSnapshot input = context.Input;
        Samples.Add(new InputActionSample2D(
            input.IsActionDown("move"), input.WasActionPressed("move"), input.WasActionReleased("move"),
            input.IsActionDown("fire"), input.WasActionPressed("fire"), input.WasActionReleased("fire"),
            input.IsDown(GameKey2D.A), input.WasPressed(GameKey2D.A),
            input.IsActionDown("missing"), input.WasActionPressed("missing"), input.WasActionReleased("missing")));
    }
}

public readonly record struct ContextRebindSample(
    bool LegacyDown, bool LegacyPressed, bool LegacyReleased,
    bool NewDown, bool NewPressed, bool NewReleased);

public sealed class ContextRebindProbeScript : IGameScript
{
    public static List<ContextRebindSample> Samples { get; } = [];
    public static InputActionMap2D ReplacementMap { get; set; } = new(new Dictionary<string, InputActionBinding2D>());
    public static bool RebindOnFirstUpdate { get; set; }

    public void OnUpdate(GameContext context, float deltaTime)
    {
        InputSnapshot input = context.Input;
        Samples.Add(new ContextRebindSample(
            input.IsActionDown("legacy-move"), input.WasActionPressed("legacy-move"), input.WasActionReleased("legacy-move"),
            input.IsActionDown("move"), input.WasActionPressed("move"), input.WasActionReleased("move")));
        if (RebindOnFirstUpdate)
        {
            RebindOnFirstUpdate = false;
            context.SetInputActionMap(ReplacementMap);
        }
    }
}

public readonly record struct RawInputSample(
    bool Down, bool Pressed, bool Released,
    bool OemDown, bool OemPressed, bool OemReleased,
    bool NumpadDown, bool NumpadPressed, bool NumpadReleased,
    bool F5Down, bool F5Pressed, bool F5Released);

public sealed class RawInputProbeScript : IGameScript
{
    public static List<RawInputSample> Samples { get; } = [];

    public void OnUpdate(GameContext context, float deltaTime)
    {
        InputSnapshot input = context.Input;
        Samples.Add(new RawInputSample(
            input.IsActionDown("physical"), input.WasActionPressed("physical"), input.WasActionReleased("physical"),
            input.IsVirtualKeyDown(220), input.WasVirtualKeyPressed(220), input.WasVirtualKeyReleased(220),
            input.IsVirtualKeyDown(97), input.WasVirtualKeyPressed(97), input.WasVirtualKeyReleased(97),
            input.IsVirtualKeyDown(116), input.WasVirtualKeyPressed(116), input.WasVirtualKeyReleased(116)));
    }
}


[GameScript("checks.physics-probe")]
public sealed class PhysicsProbeScript : IGameScript
{
    public static HashSet<string> ContactEntityIds { get; } = new(StringComparer.Ordinal);
    public static HashSet<string> TriggerEntityIds { get; } = new(StringComparer.Ordinal);

    public void OnUpdate(GameContext context, float deltaTime)
    {
        if (context.Entity.Id == "sensor")
        {
            foreach (string entityId in context.GetTriggerOverlaps())
                TriggerEntityIds.Add(entityId);
        }
        else
        {
            foreach (PhysicsContact2D contact in context.GetContacts())
                ContactEntityIds.Add(contact.OtherEntityId);
        }
    }
}
