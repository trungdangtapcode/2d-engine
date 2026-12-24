var tests = new EngineTests();
var checks = new (string Name, Action Run)[]
{
    ("scene schema serializes components and active camera", tests.SceneSchemaSerializesComponentsAndActiveCamera),
    ("scene scripts bind, enter, update and exit across restart and scene changes", tests.SceneScriptsBindEnterUpdateAndExitAcrossRestartAndChanges),
    ("script status is local to one session and clears on restart and transition", tests.ScriptStatusIsSessionLocalAndClearsOnRestartAndTransition),
    ("exported script properties bind and reject invalid values", tests.ExportedScriptPropertiesBindAndRejectInvalidValues),
    ("Box2D dynamic circle rebounds from a static floor", tests.Box2DDynamicCircleReboundsFromStaticFloor),
    ("Box2D reports manifold contacts and sensor overlaps", tests.Box2DReportsManifoldContactsAndSensorOverlaps),
    ("play session clones and restores authored scene", tests.PlaySessionClonesAndRestoresAuthoredScene),
    ("restart preserves keyboard edges and the fixed step", tests.RestartPreservesKeyboardEdgesAndFixedStep),
    ("scene changes replace the restart point and preserve held input", tests.SceneChangesReplaceRestartPointAndPreserveHeldInput),
    ("pointer coordinates and button edges survive fixed-step sampling", tests.PointerCoordinatesAndButtonEdgesSurviveFixedStepSampling),
    ("named input actions support project-defined keyboard and pointer bindings", tests.NamedInputActionsSupportProjectDefinedBindings),
    ("runtime action-map rebinding baselines held controls and discards stale edges", tests.RuntimeActionRebindingBaselinesHeldControlsAndDiscardsStaleEdges),
    ("raw virtual-key input supports OEM, F5, numpad, taps, and validation", tests.RawVirtualKeysSupportOemF5NumpadTapsAndValidation),
    ("camera entity follows its target after fixed update", tests.CameraEntityFollowsItsTargetAfterFixedUpdate),
    ("hierarchy round-trip, world transforms and invalid parents", tests.HierarchyRoundTripsWorldTransformsAndRejectsInvalidParents),
    ("scaled Box2D colliders, camera and child follow the simulated pose", tests.ScaledBox2DCollidersCameraAndChildFollowSimulatedPose),
    ("script lifecycle runs start, update, and stop", tests.ScriptLifecycleRunsStartUpdateAndStop),
};

int failed = 0;
foreach ((string name, Action run) in checks)
{
    try
    {
        run();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception error)
    {
        failed++;
        Console.Error.WriteLine($"FAIL {name}: {error.Message}");
    }
    finally
    {
        tests.Cleanup();
    }
}

Console.WriteLine($"{checks.Length - failed}/{checks.Length} checks passed.");
return failed == 0 ? 0 : 1;
