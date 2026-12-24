using System.Diagnostics;
using System.Numerics;
using Engine2D.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Workshop;

[assembly: DoNotParallelize]

[TestClass]
public sealed partial class WorkshopTests
{
    internal string? Repository { get; set; }
    private string repo => Repository ??= FindRepository();
    private static readonly string fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures");
    private static readonly string sample = Path.Combine(fixtures, "BallLab");
    private string cli => Path.Combine(repo, "tools", "Engine2D.Cli", "Engine2D.Cli.csproj");
    private string starRelay => Path.Combine(repo, "Samples", "StarRelay");

    // Match the depth of Samples/BallLab so relative engine project references still resolve.
    private string? scratch;
    private string copy => scratch ??= Path.Combine(repo, "Practice", $"Workshop check {Guid.NewGuid():N}");

    private static string FindRepository()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "2D-Engine.sln"))) return dir.FullName;
        throw new DirectoryNotFoundException("Cannot locate 2D-Engine.sln above the test output.");
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (scratch != null && Directory.Exists(scratch)) Directory.Delete(scratch, recursive: true);
    }

    [TestMethod]
    public void ProjectDraftGuardsExistingFiles() =>
        ProjectDraftChecks.Run(sample);

    [TestMethod]
    public void ScriptImportsRespectProjectBoundaries() =>
        ScriptImportChecks.Run(fixtures);

    [TestMethod]
    public void EntityIdsAndGroupsSurviveEditing() =>
        EntityIdentityChecks.Run(sample);

    [TestMethod]
    public void ProjectSettingsAndSceneButtons() =>
        ProjectWorkflowChecks.Run(sample);

    [TestMethod]
    public void SceneCatalogProtectsReferences() =>
        SceneCatalogChecks.Run(sample);

    [TestMethod]
    public void AssetMovesUpdateReferences() =>
        AssetLibraryChecks.Run(fixtures);

    [TestMethod]
    public void AllSampleScriptBindingsResolve() =>
        ScriptCatalogChecks.CheckSamples(Path.Combine(repo, "Samples"));

    [TestMethod]
    public void ScriptCatalogDiscoversAndCreatesScripts() =>
        ScriptCatalogChecks.Run(sample);

    [TestMethod]
    public void VisualStudioResolvesDiagnostics() =>
        Workshop.Checks.VisualStudioChecks.Run(sample);

    [TestMethod]
    public void EntityEditsRespectHistory() =>
        CheckEntityEdits(sample);

    [TestMethod]
    public void PngImportSurvivesProjectMove() =>
        CheckPngImport(sample, Path.Combine(repo, "tutorial", "assets", "basketball.png"), copy);

    [TestMethod]
    public void ComponentEditsRoundTrip() =>
        ComponentChecks.Run(sample, copy);

    [TestMethod]
    public void HierarchyPreservesWorldTransforms() =>
        CheckHierarchy(sample);

    [TestMethod]
    public void ScenePreviewUsesAuthoredGeometry() =>
        CheckScenePreview(sample);

    [TestMethod]
    public void PickingHitsVisibleSprites() =>
        CheckSpritePicking(sample);

    [TestMethod]
    public void SceneDragCommitsOneEdit() =>
        CheckSceneDrag(sample);

    [TestMethod]
    public void GizmosTransformSelection() =>
        GizmoChecks.Run(sample);

    [TestMethod]
    public void NavigationPreservesCursorAnchor() =>
        CheckNavigation();

    [TestMethod]
    public void CameraEditsUpdateFraming() =>
        CheckCameraEditing(sample);

    [TestMethod]
    public void CameraBindingFollowsView() =>
        CheckCameraBinding(sample);

    [TestMethod]
    public void SelectionResolvesEntityId()
    {
        var doc = new EditorSession(sample);
        doc.SelectedId = "ball";
        var ball = doc.Scene.Entities.Single(e => e.Id == "ball");
        Require(ReferenceEquals(doc.Selected, ball), "Selection must resolve to the shared scene entity.");
        doc.SelectedId = "missing";
        Require(doc.Selected is null, "Unknown IDs must clear selection.");
        Console.WriteLine("PASS TV1/TV2: Open Ball Lab and resolve the selection by ID.");
    }

    [TestMethod]
    public void EditingLevelPreservesStartupScene() => CheckScenes(starRelay, copy);

    [TestMethod]
    public Task PlaybackPausesStepsResumesAndStops() => CheckPlayback();

    [TestMethod]
    public void ScriptBindingsSurviveSaveAndReopen()
    {
        CopyBallLab();
        CheckScriptBindings(copy);
    }

    [TestMethod, TestCategory("Integration")]
    public Task PlaySceneAndPlayProjectUseDifferentTargets() =>
        CheckLaunchModes(cli, CheckScenes(starRelay, copy));

    [TestMethod, TestCategory("Integration")]
    public async Task BellboundCompletesAllThreePasses()
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.Combine(repo, "Samples", "Bellbound"),
            ArgumentList = { "run", "--", "--verify-gameplay" },
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Cannot run the Bellbound replay.");
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Console.WriteLine(await output);
        Assert.AreEqual(0, process.ExitCode, await errors);
    }

    [TestMethod, TestCategory("Integration")]
    public Task ValidationReportsMissingTextures() => CheckBallLab(checkPlay: false);

    [TestMethod, TestCategory("Integration")]
    public Task DebugPlayAndReleaseExportRecoverFromBuildErrors() => CheckBallLab(checkPlay: true);

    private void CopyBallLab()
    {
        foreach (var relative in new[]
        {
            "MyGame.csproj", "Program.cs", "project.engine2d.json", "packages.lock.json",
            "Scenes/Main.scene.json", "Scripts/BallController.cs", "Scripts/Goal.cs", "Assets/Textures/ball.png",
            "Assets/Textures/ASSET-LICENSE.txt"
        })
        {
            string target = Path.Combine(copy, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(sample, relative), target);
        }
    }

    internal async Task CheckBallLab(bool checkPlay)
    {
        CopyBallLab();
        CheckScriptBindings(copy);
        string log = await PlayService.RunCli(cli, copy, "validate");
        Require(log.Contains("Validated Engine2D"), log);
        Console.WriteLine("PASS TV4: Validate a sample in a path with spaces.");

        var saved = new EditorSession(copy) { SelectedId = "ball" };
        if (checkPlay)
        {
            saved.Move(new Vector2(480, 300));
            var build = await PlayService.BuildForPlay(cli, saved);
            Require(!saved.Dirty && new EditorSession(copy).Scene.Entities.Single(e => e.Id == "ball").Position.Y == 300,
                "Play must save applied changes before building.");
            string directory = Path.Combine(copy, "bin", "Debug", "net10.0-windows");
            Require(!Directory.Exists(Path.Combine(copy, "Build")), "Debug Play must not publish a Release.");
            Require(build.StartInfo.WorkingDirectory == directory &&
                    build.StartInfo.FileName == Path.Combine(directory, "MyGame.exe"),
                "Play must launch the Debug game.");
            var published = new EditorSession(directory);
            Require(published.Scene.Entities.Single(e => e.Id == "ball").Position.Y == 300,
                "The Debug scene did not include the saved position.");
            // Use the game's validation entry point without starting a GPU or opening a window.
            build.StartInfo.ArgumentList.Add("--validate-content");
            build.StartInfo.CreateNoWindow = true;
            using var child = Process.Start(build.StartInfo) ?? throw new InvalidOperationException("Launch failed.");
            await child.WaitForExitAsync();
            Require(child.ExitCode == 0, "The built game failed its content check.");
            Console.WriteLine("PASS TV4: Build and run the saved scene at Y = 300 in validation mode.");
            string release = Path.Combine(copy, "Build");
            string executable = Path.Combine(release, "MyGame.exe");
            float ExportedY() => new EditorSession(release).Scene.Entities.Single(e => e.Id == "ball").Position.Y;
            string exportLog = await PlayService.RunCli(cli, copy, "build");
            Require(exportLog.Contains(executable) && File.Exists(executable) && ExportedY() == 300, "Release export missing.");
            Console.WriteLine("PASS T06.2: Only Release export writes Build/MyGame.exe.");
            string brokenScript = Path.Combine(copy, "Scripts", "Broken.cs");
            File.WriteAllText(brokenScript, "#error Test invalid script");
            try
            {
                await PlayService.BuildForPlay(cli, saved);
                throw new InvalidOperationException("Play accepted a stale Debug game after a compiler error.");
            }
            catch (CliFailure ex) when (ex.Message.Contains("CS1029"))
            {
                Require(ex.Summary.Contains("Exit 1") && VisualStudioLauncher.TryParseDiagnostic(copy,
                    ex.Summary.Split('\n').Last(), out var file, out int line, out _) && file == "Scripts/Broken.cs" && line == 1,
                    "The first compiler error must be visible and open the correct source line.");
                Console.WriteLine("PASS T13: A compiler error blocks launch and identifies the source line.");
            }
            saved.Move(new Vector2(480, 200));
            saved.Save();
            try
            {
                await PlayService.RunCli(cli, copy, "build");
                throw new InvalidOperationException("Release export accepted a broken script.");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("CS1029") && ex.Message.Contains("Broken.cs"))
            {
                Require(File.Exists(executable) && ExportedY() == 300, "Failed export replaced the previous build.");
            }
            File.Delete(brokenScript);
            await PlayService.RunCli(cli, copy, "build");
            Require(File.Exists(executable) && ExportedY() == 200, "Retry did not export the updated scene.");
            Console.WriteLine("PASS T11: Failed export preserves the previous build and retry publishes the saved scene.");
        }

        // Remove only the copy's texture. The tracked sample stays intact.
        File.Delete(Path.Combine(copy, "Assets", "Textures", "ball.png"));
        try
        {
            await PlayService.RunCli(cli, copy, "validate");
            throw new InvalidOperationException("Validation accepted a missing texture.");
        }
        catch (CliFailure ex) when (ex.Message.Contains("Exit 1") && ex.Message.Contains("Assets/Textures/ball.png"))
        {
            Require(ex.Summary.Contains("Assets/Textures/ball.png"), "The failure summary lost the missing file path.");
            Console.WriteLine("PASS TV4: Report the missing image path and exit code.");
        }
        if (checkPlay)
        {
            try
            {
                await PlayService.BuildForPlay(cli, saved);
                throw new InvalidOperationException("Play accepted an old build after a missing texture.");
            }
            catch (InvalidDataException ex) when (ex.Message.Contains("Assets/Textures/ball.png"))
            {
                Require(File.Exists(Path.Combine(copy, "Build", "MyGame.exe")), "Expected the old build to remain.");
                Console.WriteLine("PASS TV4: Missing source assets block stale Debug games.");
            }
        }
    }
}
