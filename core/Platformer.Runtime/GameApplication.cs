using System.Diagnostics;
using Platformer.Core;
using Platformer.Runtime.Windows;
using Platformer.Workshop;

namespace Platformer.Runtime;

/// <summary>Runs a platformer workspace in a native Windows window using either GPU backend.</summary>
public static class GameApplication
{
    private const int KeyA = 0x41;
    private const int KeyD = 0x44;
    private const int KeyLeft = 0x25;
    private const int KeyRight = 0x27;
    private const int KeySpace = 0x20;
    private const int KeyR = 0x52;

    /// <summary>
    /// Opens the workspace game window and runs its fixed-step simulation until the player closes it.
    /// Call this from the application's main thread. It owns the window, session and renderer for the duration.
    /// </summary>
    public static int Run(Workspace workspace, IGameScript? script = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        workspace.Level.Validate();
        workspace.PlayerImage.Validate();
        script ??= DefaultGameScript.Instance;

        using var window = new GameWindow(workspace.Title, workspace.Width, workspace.Height);
        using var session = new PlatformerSession();
        session.UseLevel(workspace.Level);
        session.Play();

        (int initialWidth, int initialHeight) = window.ClientSize;
        initialWidth = Math.Max(1, initialWidth);
        initialHeight = Math.Max(1, initialHeight);

        // Dispose the graphics child before destroying its parent native window.
        using (var painter = new ScenePainter(window.Handle, workspace.Backend,
                   initialWidth, initialHeight, workspace.PlayerImage))
        {
            var clock = Stopwatch.StartNew();
            long previousTimestamp = clock.ElapsedTicks;
            bool previousJumpDown = false;
            bool previousRestartDown = false;
            int painterWidth = initialWidth;
            int painterHeight = initialHeight;
            PlayState? shownState = null;

            // Paint once while the parent window is still hidden. The first visible frame is the game.
            painter.Draw(session, workspace.FollowPlayer);
            window.Show();

            while (window.PumpEvents())
            {
                if (window.IsMinimized)
                {
                    Thread.Sleep(25);
                    previousTimestamp = clock.ElapsedTicks;
                    continue;
                }

                (int width, int height) = window.ClientSize;
                if (width <= 0 || height <= 0)
                {
                    Thread.Sleep(10);
                    previousTimestamp = clock.ElapsedTicks;
                    continue;
                }
                if (width != painterWidth || height != painterHeight)
                {
                    painter.Resize(width, height);
                    painterWidth = width;
                    painterHeight = height;
                }

                long timestamp = clock.ElapsedTicks;
                double elapsedSeconds = (timestamp - previousTimestamp) / (double)Stopwatch.Frequency;
                previousTimestamp = timestamp;

                bool jumpDown = window.IsDown(KeySpace);
                bool restartDown = window.IsDown(KeyR);
                if (restartDown && !previousRestartDown)
                {
                    session.Play();
                    elapsedSeconds = 0;
                }

                PlayerInput input = new(
                    Left: window.IsDown(KeyA) || window.IsDown(KeyLeft),
                    Right: window.IsDown(KeyD) || window.IsDown(KeyRight),
                    JumpPressed: jumpDown && !previousJumpDown);
                previousJumpDown = jumpDown;
                previousRestartDown = restartDown;

                Game game = session.Game!;
                input = script.ReadInput(input, game);
                session.Advance(elapsedSeconds, input.Left, input.Right, input.JumpPressed);
                painter.Draw(session, workspace.FollowPlayer);

                PlayState state = session.Game!.State;
                if (state != shownState)
                {
                    window.SetTitle(state switch
                    {
                        PlayState.Won => $"{workspace.Title} — Level complete",
                        PlayState.Lost => $"{workspace.Title} — Game over",
                        _ => workspace.Title
                    });
                    shownState = state;
                }

                // Keep the standalone player responsive without spinning a full CPU core.
                long frameTicks = clock.ElapsedTicks - timestamp;
                long remainingTicks = Stopwatch.Frequency / 60 - frameTicks;
                if (remainingTicks > 0)
                    Thread.Sleep(Math.Max(1, (int)(remainingTicks * 1000 / Stopwatch.Frequency)));
            }
        }

        return 0;
    }
}
