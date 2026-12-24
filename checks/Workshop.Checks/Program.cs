using System.Numerics;
using Engine2D.Core;
using Engine2D.Runtime;
using Workshop;

if (args is ["--playback-child"])
{
    var scene = new Scene2D
    {
        Entities = [new Entity2D { Id = "counter", Script = new ScriptComponent { TypeId = "tick" } }]
    };
    using var player = new GameSession2D(scene, new Dictionary<string, Func<IGameScript>> { ["tick"] = () => new Tick() });
    var controls = new EditorPlayback();
    EditorPlayback.Reply("running");
    int frames = 0;
    while (controls.Poll())
    {
        controls.Update(player, player.FixedStepSeconds, new InputSnapshot());
        if (++frames % 10 == 0) Console.WriteLine($"tick {player.RuntimeScene.Entities[0].Position.X}");
        Thread.Sleep(5);
    }
    return 0;
}

if (args is ["--playback"])
{
    await new WorkshopTests().PlaybackPausesStepsResumesAndStops();
    return 0;
}

var suite = new WorkshopTests();
if (args.Length > 0 && !args[0].StartsWith("--")) suite.Repository = Path.GetFullPath(args[0]);
try
{
    suite.ProjectDraftGuardsExistingFiles();
    suite.ScriptImportsRespectProjectBoundaries();
    suite.EntityIdsAndGroupsSurviveEditing();
    suite.ProjectSettingsAndSceneButtons();
    suite.SceneCatalogProtectsReferences();
    suite.AssetMovesUpdateReferences();
    suite.AllSampleScriptBindingsResolve();
    suite.ScriptCatalogDiscoversAndCreatesScripts();
    suite.VisualStudioResolvesDiagnostics();
    suite.EntityEditsRespectHistory();
    suite.PngImportSurvivesProjectMove();
    suite.ComponentEditsRoundTrip();
    suite.HierarchyPreservesWorldTransforms();
    suite.ScenePreviewUsesAuthoredGeometry();
    suite.PickingHitsVisibleSprites();
    suite.SceneDragCommitsOneEdit();
    suite.GizmosTransformSelection();
    suite.NavigationPreservesCursorAnchor();
    suite.CameraEditsUpdateFraming();
    suite.CameraBindingFollowsView();
    bool playBuild = args.Contains("--play-build");
    if (args.Contains("--scenes-only"))
    {
        if (playBuild) await suite.PlaySceneAndPlayProjectUseDifferentTargets();
        else suite.EditingLevelPreservesStartupScene();
    }
    else
    {
        suite.SelectionResolvesEntityId();
        await suite.CheckBallLab(playBuild);
    }
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"FAIL: {ex.Message}");
    return 1;
}
finally
{
    suite.Cleanup();
}

internal sealed class Tick : IGameScript
{
    public void OnUpdate(GameContext context, float deltaTime) => context.Entity.Position += Vector2.UnitX;
}
