using System.Numerics;
using Engine2D.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: DoNotParallelize]

[TestClass]
public sealed class PointerProbeTests
{
    private static readonly IReadOnlyDictionary<string, Func<IGameScript>> Scripts =
        new Dictionary<string, Func<IGameScript>>
        {
            ["lab.ball"] = static () => new BallController(),
            ["lab.goal"] = static () => new Goal()
        };

    internal string? ProjectRoot { get; init; }

    [TestMethod]
    public void UpperRightClickPushesBallUpAndRight()
    {
        using GameSession2D session = CreateSession();
        Vector2 target = new(680, 80);
        PointerSnapshot2D pointer = new(target, target, PointerButton2D.Left);
        session.Advance(session.FixedStepSeconds, new InputSnapshot(pointer));

        Vector2 velocity = Ball(session).Rigidbody!.LinearVelocity;
        Assert.IsTrue(velocity.X > 100 && velocity.Y < -20,
            $"Upper-right click should push diagonally up/right; got {velocity}.");
    }

    [TestMethod]
    public void PointerImpulseRetainsHorizontalMomentumWhileIdle()
    {
        using GameSession2D session = CreateSession();
        Vector2 target = new(680, 80);
        session.Advance(session.FixedStepSeconds,
            new InputSnapshot(new PointerSnapshot2D(target, target, PointerButton2D.Left)));
        session.Advance(session.FixedStepSeconds, new InputSnapshot());

        Vector2 coast = Ball(session).Rigidbody!.LinearVelocity;
        Assert.IsGreaterThan(100f, coast.X,
            $"Mouse impulse should retain horizontal momentum while idle; got {coast}.");
    }

    [TestMethod]
    public void LowerLeftClickPushesBallDownAndLeft()
    {
        using GameSession2D session = CreateSession();
        Vector2 target = new(280, 350);
        session.Advance(session.FixedStepSeconds,
            new InputSnapshot(new PointerSnapshot2D(target, target, PointerButton2D.Left)));

        Vector2 velocity = Ball(session).Rigidbody!.LinearVelocity;
        Assert.IsTrue(velocity.X < -100 && velocity.Y > 20,
            $"Lower-left click should push diagonally down/left; got {velocity}.");
    }

    [TestMethod]
    public void ClickOutsideViewportDoesNotApplyImpulse()
    {
        using GameSession2D session = CreateSession();
        session.Advance(session.FixedStepSeconds,
            new InputSnapshot(new PointerSnapshot2D(ButtonsDown: PointerButton2D.Left)));

        Vector2 velocity = Ball(session).Rigidbody!.LinearVelocity;
        Assert.IsTrue(MathF.Abs(velocity.X) < 0.01f && velocity.Y > 0,
            $"Click outside viewport must not apply a pointer impulse; got {velocity}.");
    }

    [TestMethod]
    public void RightKeyKeepsAuthoredSpeed()
    {
        using GameSession2D session = CreateSession();
        session.Advance(session.FixedStepSeconds, new InputSnapshot([GameKey2D.Right]));

        Vector2 velocity = Ball(session).Rigidbody!.LinearVelocity;
        Assert.AreEqual(220f, velocity.X, 0.01f,
            $"Keyboard control should keep its authored 220 px/s speed; got {velocity}.");
    }

    [TestMethod]
    public void RemappedMovementUsesNewBindingOnly()
    {
        Dictionary<string, InputActionBinding2D> actions = DefaultActions();
        actions["right"] = new InputActionBinding2D { Keys = [GameKey2D.I] };
        using GameSession2D session = CreateSession(actions);

        session.Advance(session.FixedStepSeconds, new InputSnapshot([GameKey2D.Right]));
        Assert.AreEqual(0f, Ball(session).Rigidbody!.LinearVelocity.X, 0.01f,
            "The removed right-arrow binding still moves the ball.");
        session.Advance(session.FixedStepSeconds, new InputSnapshot([GameKey2D.I]));
        Assert.AreEqual(220f, Ball(session).Rigidbody!.LinearVelocity.X, 0.01f,
            "The remapped right action did not move the ball.");
    }

    [TestMethod]
    public void RemappedPointerUsesNewBindingOnly()
    {
        Dictionary<string, InputActionBinding2D> actions = DefaultActions();
        actions["impulse"] = new InputActionBinding2D { PointerButtons = [PointerButton2D.Right] };
        using GameSession2D session = CreateSession(actions);
        Vector2 target = new(680, 80);

        session.Advance(session.FixedStepSeconds,
            new InputSnapshot(new PointerSnapshot2D(target, target, PointerButton2D.Left)));
        Assert.IsLessThan(1f, Ball(session).Rigidbody!.LinearVelocity.X,
            "The removed left-click impulse binding still pushes the ball.");
        session.Advance(session.FixedStepSeconds,
            new InputSnapshot(new PointerSnapshot2D(target, target, PointerButton2D.Right)));
        Assert.IsGreaterThan(100f, Ball(session).Rigidbody!.LinearVelocity.X,
            "The remapped right-click impulse did not push the ball.");
    }

    [TestMethod]
    public void MovedGoalLatchesWinAndUsesConfiguredRestartTwice()
    {
        Scene2D authored = LoadAuthoredScene();
        Entity2D? goal = authored.Entities.SingleOrDefault(entity => entity.Id == "goal");
        if (goal is null)
            Assert.Inconclusive("This project has no Goal entity; the tutorial project supports pointer and movement checks without Goal.");

        Assert.AreEqual("lab.goal", goal.Script?.TypeId,
            "Attach lab.goal to Goal in Workshop before checking trigger behavior.");
        Vector2 oldPosition = goal.Position;
        goal.Position = new(180, 440);
        Dictionary<string, InputActionBinding2D> actions = DefaultActions();
        actions["restart"] = new InputActionBinding2D { Keys = [GameKey2D.Escape] };
        using GameSession2D session = new(authored, Scripts, new InputActionMap2D(actions));
        Vector2 start = Ball(session).Position;

        for (int round = 0; round < 2; round++)
        {
            Assert.IsNull(session.StatusText, "A new round must start without a win message.");
            for (int i = 0; i < 240; i++) session.StepOnce(new InputSnapshot([GameKey2D.D]));
            Assert.IsTrue(Ball(session).Position.X > oldPosition.X && session.StatusText is null,
                "The old goal still wins.");
            for (int i = 0; i < 300; i++) session.StepOnce(new InputSnapshot([GameKey2D.A]));
            Assert.AreEqual("You win! Use the configured restart action.", session.StatusText,
                "The moved goal did not latch the win.");
            session.StepOnce(new InputSnapshot([GameKey2D.R]));
            Assert.AreEqual("You win! Use the configured restart action.", session.StatusText,
                "The removed R restart binding still resets the game.");
            session.StepOnce(new InputSnapshot([GameKey2D.Escape]));
            Assert.IsNull(session.StatusText, "Configured restart should clear the win status.");
            Assert.AreEqual(start, Ball(session).Position,
                $"Expected restart at {start}, got {Ball(session).Position}.");
        }
    }

    private GameSession2D CreateSession(Dictionary<string, InputActionBinding2D>? actions = null) =>
        new(LoadAuthoredScene(), Scripts, new InputActionMap2D(actions ?? DefaultActions()));

    private Scene2D LoadAuthoredScene()
    {
        string scenePath = ProjectRoot is null
            ? Path.Combine(AppContext.BaseDirectory, "Fixtures", "BallLab", "Scenes", "Main.scene.json")
            : Path.Combine(ProjectRoot, "Scenes", "Main.scene.json");
        return Scene2D.Load(scenePath);
    }

    private static Dictionary<string, InputActionBinding2D> DefaultActions() => new(StringComparer.Ordinal)
    {
        ["left"] = new() { Keys = [GameKey2D.A, GameKey2D.Left] },
        ["right"] = new() { Keys = [GameKey2D.D, GameKey2D.Right] },
        ["restart"] = new() { Keys = [GameKey2D.R] },
        ["impulse"] = new() { PointerButtons = [PointerButton2D.Left] }
    };

    private static Entity2D Ball(GameSession2D session) =>
        session.RuntimeScene.Entities.Single(entity => entity.Id == "ball");
}
