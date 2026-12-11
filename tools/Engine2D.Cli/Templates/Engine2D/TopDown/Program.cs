using Engine2D.Core;
using Engine2D.Runtime;
using System.Numerics;

try
{
    string projectDirectory = AppContext.BaseDirectory;
    Engine2DWorkspace workspace = Engine2DWorkspace.Load(projectDirectory);
    var gameState = new RelicRoomsState();
    IReadOnlyDictionary<string, Func<IGameScript>> scripts = CreateScripts(gameState);

    if (args is ["--validate-content"])
    {
        WorkspaceValidationResult result = Engine2DGame.ValidateContent(workspace, scripts);
        foreach (string error in result.Errors) Console.Error.WriteLine(error);
        if (result.IsValid) Console.WriteLine("Relic Rooms content is valid.");
        return result.IsValid ? 0 : 1;
    }

    if (args is ["--verify-gameplay"])
        return VerifyGameplay(workspace, scripts, gameState);

    return Engine2DGame.Run(workspace, scriptFactories: scripts, statusText: () => gameState.Won
        ? "All relics delivered. R to restart"
        : $"Relics {gameState.RelicCount}/3 | WASD or arrows to move");
}
catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or
                               ArgumentException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static IReadOnlyDictionary<string, Func<IGameScript>> CreateScripts(RelicRoomsState state) =>
    new Dictionary<string, Func<IGameScript>>(StringComparer.Ordinal)
    {
        ["topdown.player"] = () => new TopDownPlayerController(state),
        ["topdown.relic"] = () => new RelicPickup(state),
        ["topdown.exit"] = () => new RelicExit(state)
    };

static int VerifyGameplay(Engine2DWorkspace workspace, IReadOnlyDictionary<string, Func<IGameScript>> scripts, RelicRoomsState state)
{
    state.Reset();
    using GameSession2D session = Engine2DGame.CreateSession(workspace, scriptFactories: scripts);
    Vector2 start = PlayerPosition(session);
    for (int frame = 0; frame < 40; frame++)
        session.Advance(session.FixedStepSeconds, new InputSnapshot([GameKey2D.Left]));
    Vector2 wallStop = PlayerPosition(session);
    if (wallStop.X < 118 || wallStop.X > 128 || MathF.Abs(wallStop.Y - start.Y) > 1)
    {
        Console.Error.WriteLine($"Relic Rooms replay did not stop at the west wall; player={wallStop}.");
        return 1;
    }

    Vector2[] waypoints = [new(380, 180), new(420, 360), new(650, 360), new(910, 180), new(930, 540), new(1110, 360)];
    foreach (Vector2 waypoint in waypoints)
    {
        if (!MovePlayerTo(session, waypoint))
        {
            Console.Error.WriteLine($"Relic Rooms replay could not reach waypoint {waypoint}; player={PlayerPosition(session)}.");
            return 1;
        }
    }

    if (!state.Won || state.RelicCount != 3)
    {
        Console.Error.WriteLine($"Relic Rooms replay did not win (relics={state.RelicCount}, player={PlayerPosition(session)}).");
        return 1;
    }

    session.Advance(session.FixedStepSeconds, new InputSnapshot([GameKey2D.R]));
    session.Advance(session.FixedStepSeconds, new InputSnapshot());
    bool restarted = !state.Won && state.RelicCount == 0 &&
        session.RuntimeScene.Entities.Count(entity => entity.Script?.TypeId == "topdown.relic") == 3 &&
        Vector2.Distance(PlayerPosition(session), start) <= 8;
    if (!restarted)
    {
        Console.Error.WriteLine("Relic Rooms did not restore its authored scene after the restart input.");
        return 1;
    }

    Console.WriteLine("Relic Rooms gameplay passed: two-axis movement, Box2D wall collisions, all relics, exit, and restart.");
    return 0;
}

static bool MovePlayerTo(GameSession2D session, Vector2 target)
{
    for (int frame = 0; frame < 720; frame++)
    {
        Vector2 delta = target - PlayerPosition(session);
        if (delta.Length() <= 18) return true;
        Vector2 direction = Vector2.Normalize(delta);
        List<GameKey2D> keys = [];
        if (direction.X < -0.2f) keys.Add(GameKey2D.Left);
        if (direction.X > 0.2f) keys.Add(GameKey2D.Right);
        if (direction.Y < -0.2f) keys.Add(GameKey2D.Up);
        if (direction.Y > 0.2f) keys.Add(GameKey2D.Down);
        session.Advance(session.FixedStepSeconds, new InputSnapshot(keys));
    }
    return Vector2.Distance(PlayerPosition(session), target) <= 30;
}

static Vector2 PlayerPosition(GameSession2D session) =>
    session.RuntimeScene.Entities.Single(entity => entity.Id == "player").Position;
