using Engine2D.Core;
using Engine2D.Runtime;
using System.Numerics;

try
{
    string projectDirectory = AppContext.BaseDirectory;
    Engine2DWorkspace workspace = Engine2DWorkspace.Load(projectDirectory);
    var gameState = new BridgeRunState();
    IReadOnlyDictionary<string, Func<IGameScript>> scripts = CreateScripts(gameState);

    if (args is ["--validate-content"])
    {
        WorkspaceValidationResult result = Engine2DGame.ValidateContent(workspace, scripts);
        foreach (string error in result.Errors) Console.Error.WriteLine(error);
        if (result.IsValid) Console.WriteLine("Bridge Run content is valid.");
        return result.IsValid ? 0 : 1;
    }

    if (args is ["--verify-gameplay"])
        return VerifyGameplay(workspace, scripts, gameState);

    return Engine2DGame.Run(workspace, scriptFactories: scripts, statusText: () =>
        gameState.Won ? $"Victory - {gameState.BeaconCount}/3 beacons - R restart" :
        gameState.Lost ? "Fell from the bridge - R restart" :
        $"Beacons {gameState.BeaconCount}/3 - A/D move - Space jump - R restart");
}
catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or
                               ArgumentException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static IReadOnlyDictionary<string, Func<IGameScript>> CreateScripts(BridgeRunState state) =>
    new Dictionary<string, Func<IGameScript>>(StringComparer.Ordinal)
    {
        ["bridge.player"] = () => new BridgePlayerController(state),
        ["bridge.beacon"] = () => new BridgeBeacon(state),
        ["bridge.exit"] = () => new BridgeExit(state)
    };

static int VerifyGameplay(Engine2DWorkspace workspace, IReadOnlyDictionary<string, Func<IGameScript>> scripts, BridgeRunState state)
{
    state.Reset();
    using GameSession2D session = Engine2DGame.CreateSession(workspace, scriptFactories: scripts);
    float step = session.FixedStepSeconds;
    int nextJump = 0;
    float[] jumpFromX = [300, 550, 800];

    for (int frame = 0; frame < 3600 && !state.Won && !state.Lost; frame++)
    {
        Entity2D player = session.RuntimeScene.Entities.Single(entity => entity.Id == "player");
        List<GameKey2D> keys = [GameKey2D.Right];
        if (state.Grounded && nextJump < jumpFromX.Length && player.Position.X >= jumpFromX[nextJump])
        {
            keys.Add(GameKey2D.Space);
            nextJump++;
        }

        session.Advance(step, new InputSnapshot(keys));
        if (player.Position.X >= 1250) break;
    }

    if (!state.Won)
    {
        Entity2D failedPlayer = session.RuntimeScene.Entities.Single(entity => entity.Id == "player");
        Console.Error.WriteLine($"Bridge Run replay did not win (beacons={state.BeaconCount}, player={failedPlayer.Position}, velocity={failedPlayer.Rigidbody?.LinearVelocity}, grounded={state.Grounded}, lost={state.Lost}).");
        return 1;
    }

    session.Advance(step, new InputSnapshot([GameKey2D.R]));
    session.Advance(step, new InputSnapshot());
    bool restarted = !state.Won && state.BeaconCount == 0 && session.RuntimeScene.Entities.Count(entity => entity.Id.StartsWith("beacon-", StringComparison.Ordinal)) == 3;
    if (!restarted)
    {
        Console.Error.WriteLine("Bridge Run did not restore the authored scene after the restart input.");
        return 1;
    }

    Console.WriteLine("Bridge Run gameplay passed: physics movement, all beacons, exit, and restart.");
    return 0;
}
