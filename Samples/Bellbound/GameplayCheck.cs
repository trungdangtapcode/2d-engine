using Engine2D.Core;
using Engine2D.Runtime;

internal static class GameplayCheck
{
    public static int Run(Engine2DWorkspace workspace)
    {
        using var session = Engine2DGame.CreateSession(workspace);
        session.StepOnce(new InputSnapshot([GameKey2D.Down]));
        session.StepOnce(new InputSnapshot([GameKey2D.Enter]));
        Require(session.RuntimeScene.Name == "Amber Falls", "Menu selection did not open the second pass.");
        session.StepOnce(new InputSnapshot([GameKey2D.M]));
        Require(session.RuntimeScene.Name == "Trail Map", "Could not return to the map.");

        session.StepOnce(new InputSnapshot([GameKey2D.Digit1]));
        var first = session.RuntimeScene;
        for (int frame = 0; frame < 420 && session.StatusText != "Out of hearts"; frame++)
            session.StepOnce(new InputSnapshot([GameKey2D.D]));
        Require(first.InGroup("game-over").Single().Enabled && !first.InGroup("coins").Any(e => e.Id == "coin1"),
            "Walking off the edge should cost all three hearts and preserve collected coins.");
        session.StepOnce(new InputSnapshot([GameKey2D.R]));
        Require(session.RuntimeScene != first && !session.RuntimeScene.InGroup("game-over").Single().Enabled &&
            session.RuntimeScene.InGroup("coins").Any(e => e.Id == "coin1"), "Restart did not restore the level.");

        // Drive the same session through the campaign using only input snapshots.
        Cross(session, "Sunlit Pass", "Amber Falls", [520, 778, 1020, 1295, 1605]);
        Cross(session, "Amber Falls", "Moon Ridge", [470, 700, 968, 1356, 1880, 2150]);
        Cross(session, "Moon Ridge", "Delivered", [258, 370, 632, 880, 1250, 1650, 1948, 2240, 2530]);
        session.StepOnce(new InputSnapshot([GameKey2D.Enter]));
        Require(session.RuntimeScene.Name == "Trail Map", "The delivery screen did not return to the map.");
        Console.WriteLine("PASS Bellbound campaign, menu, loss and retry.");
        return 0;
    }

    private static void Cross(GameSession2D session, string name, string next, int[] takeoffs)
    {
        var scene = session.RuntimeScene;
        Require(scene.Name == name, $"Expected {name}, got {scene.Name}.");
        var player = scene.Entities.Single(e => e.Id == "player");
        var camera = scene.Entities.Single(e => e.Id == scene.ActiveCameraEntityId);
        int enemies = scene.InGroup("beetles").Count(), coins = scene.InGroup("coins").Count();
        int index = 0, hold = 0;
        HashSet<string> poses = [];
        for (int frame = 0; frame < 600 && scene == session.RuntimeScene; frame++)
        {
            if (index < takeoffs.Length && player.Position.X >= takeoffs[index])
            {
                hold = 27;
                index++;
            }
            session.StepOnce(hold-- > 0 ? new InputSnapshot([GameKey2D.D, GameKey2D.Space])
                                         : new InputSnapshot([GameKey2D.D]));
            Require(player.Sprite != null && scene.InGroup("hearts").All(e => e.Sprite!.AssetPath == "Assets/Heart0.png"),
                $"{name} lost a heart at frame {frame}.");
            poses.Add(player.Sprite!.AssetPath);
        }
        Require(session.RuntimeScene.Name == next, $"{name} failed to reach {next}. Last position {player.Position}.");
        Require(coins > scene.InGroup("coins").Count() && enemies > scene.InGroup("beetles").Count(),
            $"{name} missed the pickups or stomps.");
        Require(camera.Position.X == scene.Size.X - 480, $"{name} did not scroll to the final bell.");
        Require(poses.IsSupersetOf(["Assets/Hare1.png", "Assets/Hare2.png", "Assets/Hare3.png"]),
            $"{name} missed a running or jumping pose.");
        if (name == "Moon Ridge") Require(!scene.InGroup("crates").Any(), "Head bump did not break the star crate.");
        Console.WriteLine($"PASS {name} with {coins - scene.InGroup("coins").Count()} coins and all hearts.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
