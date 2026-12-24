using Microsoft.VisualStudio.TestTools.UnitTesting;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Usage: BallLab.PointerProbe <path-to-engine2d-ball-lab>");
            return 2;
        }

        var probe = new PointerProbeTests { ProjectRoot = Path.GetFullPath(args[0]) };
        var checks = new (string Name, Action Run)[]
        {
            ("upper-right room click", probe.UpperRightClickPushesBallUpAndRight),
            ("idle coast", probe.PointerImpulseRetainsHorizontalMomentumWhileIdle),
            ("lower-left room click", probe.LowerLeftClickPushesBallDownAndLeft),
            ("outside click", probe.ClickOutsideViewportDoesNotApplyImpulse),
            ("keyboard compatibility", probe.RightKeyKeepsAuthoredSpeed),
            ("movement rebinding", probe.RemappedMovementUsesNewBindingOnly),
            ("pointer rebinding", probe.RemappedPointerUsesNewBindingOnly),
            ("moved goal and restart", probe.MovedGoalLatchesWinAndUsesConfiguredRestartTwice)
        };

        try
        {
            foreach ((string name, Action run) in checks)
            {
                try
                {
                    run();
                    Console.WriteLine($"PASS {name}");
                }
                catch (AssertInconclusiveException ex)
                {
                    Console.WriteLine($"INCONCLUSIVE {name}: {ex.Message}");
                }
            }
            return 0;
        }
        catch (AssertFailedException ex)
        {
            Console.Error.WriteLine($"FAIL {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"FAIL {ex}");
            return 1;
        }
    }
}
