using Workshop;

internal static class ScriptCatalogChecks
{
    public static void CheckSamples(string samples)
    {
        foreach (string name in new[] { "BallLab", "StarRelay", "BridgeRun", "RelicRooms", "Bellbound" })
        {
            string root = Path.Combine(samples, name);
            Require(File.Exists(Path.Combine(root, "MyGame.csproj")), $"Missing game project for {name}.");
            var session = new EditorSession(root);
            var catalog = ScriptCatalog.Scan(root);
            Require(catalog.Errors.Count == 0, $"{name}: {string.Join(Environment.NewLine, catalog.Errors)}");
            foreach (var entry in session.Workspace.Settings.Scenes)
            {
                var scene = session.OpenScene(entry.Id).Scene;
                if (scene.Script is { } script)
                    Require(catalog.Scripts.Any(s => s.IsScene && s.TypeId == script.TypeId),
                        $"{name}/{entry.Id}: missing scene script {script.TypeId}.");
                foreach (var entity in scene.Entities)
                    if (entity.Script is { } binding)
                        Require(catalog.Scripts.Any(s => !s.IsScene && s.TypeId == binding.TypeId),
                            $"{name}/{entry.Id}/{entity.Id}: missing entity script {binding.TypeId}.");
            }
        }
        Console.WriteLine("PASS Workshop: all sample scenes open and their scripts resolve in the Inspector.");
    }

    public static void Run(string gameRoot)
    {
        ScriptCatalog sample = ScriptCatalog.Scan(gameRoot);
        Require(sample.Scripts.Any(script => script.TypeId == "lab.ball" &&
            script.ClassName == "BallController" && script.RelativePath == "Scripts/BallController.cs"),
            "Ball Lab's attached game script was not found.");
        Require(sample.Scripts.Any(script => script.TypeId == "engine2d.scene-button" &&
            script.IsBuiltIn && script.ClassName == "Engine2D.SceneButton"),
            "The reusable engine scene button must be available in the attach list.");

        string root = Path.Combine(Path.GetTempPath(), "script-catalog-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            ScriptCatalog empty = ScriptCatalog.Scan(root);
            Require(empty.Scripts.Any(script => script.IsBuiltIn && script.TypeId == "engine2d.scene-button"),
                "The built-in scene button must be available in an empty project.");
            Reject(() => empty.Create("SceneButton", "engine2d.scene-button"), "reserved built-in button ID");
            Write("Scripts/Player/Player.cs", """
                using Engine2D.Core;
                namespace Demo;
                [GameScript("demo.player")]
                public sealed class Player : IGameScript { }
                """);
            Write("Scripts/Helper.cs", """
                public sealed class Helper { }
                public sealed class OtherHelper { }
                """);
            Write("Scripts/Player/Incomplete.cs", """
                #error Deliberate compiler error
                using Engine2D.Core;
                [GameScript("demo.incomplete")]
                public sealed class Incomplete : IGameScript { }
                public class TypingInProgress
                """);
            Write("Scripts/BadTypes.cs", """
                using Engine2D.Core;
                [GameScript("demo.abstract")]
                public abstract class AbstractScript : IGameScript { }
                [GameScript("demo.generic")]
                public sealed class GenericScript<T> : IGameScript { }
                [GameScript("demo.no-constructor")]
                public sealed class ConstructorScript : IGameScript { public ConstructorScript(int value) { } }
                """);

            ScriptCatalog catalog = ScriptCatalog.Scan(root);
            Require(catalog.Files.Count == 4 && catalog.Files.Contains("Scripts/Player/Incomplete.cs"),
                "The browser must keep all recursive C# source files, including files with compiler errors.");
            Require(catalog.Scripts.Any(script => script.TypeId == "demo.incomplete"),
                "#error or an unrelated incomplete declaration must not hide an otherwise parseable script.");
            Require(!catalog.Scripts.Any(script => script.TypeId is "demo.abstract" or "demo.generic" or "demo.no-constructor"),
                "Only public, concrete, nongeneric types with public parameterless constructors are attachable.");

            ScriptEntry game = catalog.Create("LevelManager", "demo.level-manager");
            ScriptEntry scene = catalog.Create("MenuScene", "demo.menu", isScene: true);
            Require(game.RelativePath == "Scripts/LevelManager.cs" && !game.IsScene &&
                File.ReadAllText(Path.Combine(root, "Scripts", "LevelManager.cs")).Contains("IGameScript"),
                "Create Game Script did not write the expected C# skeleton.");
            string sceneSource = File.ReadAllText(Path.Combine(root, "Scripts", "MenuScene.cs"));
            Require(scene.IsScene && sceneSource.Contains("ISceneScript") &&
                sceneSource.Contains("OnEnter(SceneContext context)") && sceneSource.Contains("OnUpdate(SceneContext context, float deltaTime)") &&
                sceneSource.Contains("OnExit(SceneContext context)"), "Create Scene Script did not write its lifecycle skeleton.");
            Reject(() => catalog.Create("Bad Name", "demo.invalid"), "invalid class identifier");
            Reject(() => catalog.Create("BadId", "Bad.Id"), "invalid stable ID");
            Reject(() => catalog.Create("OtherPlayer", "demo.player"), "duplicate stable ID");
            Reject(() => catalog.Create("OtherHelper", "demo.helper"), "class in another file");
            Reject(() => catalog.Create("AnotherScene", "demo.menu", true), "reused ID before Refresh");
            Reject(() => catalog.Create("LevelManager", "demo.other"), "existing file");
            Require(!File.Exists(Path.Combine(root, "Scripts", "Bad Name.cs")) &&
                !File.Exists(Path.Combine(root, "Scripts", "BadId.cs")) &&
                !File.Exists(Path.Combine(root, "Scripts", "OtherPlayer.cs")),
                "A rejected create operation must not leave a file behind.");
            Console.WriteLine("PASS T18: recursive source catalog, #error visibility, game and scene templates, ID and file collision guards.");

            Write("Scripts/Conflicts/First.cs", """
                using Engine2D.Core;
                [GameScript("duplicate.id")]
                public sealed class First : IGameScript { }
                """);
            Write("Scripts/Conflicts/Second.cs", """
                using Engine2D.Core;
                [GameScript("duplicate.id")]
                public sealed class Second : IGameScript { }
                """);
            ScriptCatalog conflicted = ScriptCatalog.Scan(root);
            Require(conflicted.Files.Contains("Scripts/Conflicts/First.cs") &&
                conflicted.Files.Contains("Scripts/Conflicts/Second.cs") &&
                conflicted.Errors.Any(error => error.Contains("duplicate.id", StringComparison.Ordinal)) &&
                !conflicted.Scripts.Any(script => script.TypeId == "duplicate.id"),
                "Duplicate IDs must remain visible as a recoverable error and never appear in the attach list.");
            Reject(() => conflicted.Create("Third", "duplicate.id"), "duplicate ID stays reserved");
            Console.WriteLine("PASS T18: duplicate IDs are reported and excluded from attachment while source remains browsable.");

            void Write(string relative, string source)
            {
                string path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, source);
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void Reject(Action action, string context)
    {
        try { action(); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException) { return; }
        throw new InvalidOperationException($"Expected catalog to reject {context}.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
