using System.Numerics;
using System.Runtime.InteropServices;
using Platformer.Core;
using Platformer.Graphics;

namespace Platformer.Workshop;

/// <summary>Draws the same authored or playable scene through either GPU backend.</summary>
public sealed class ScenePainter : IDisposable
{
    private const float FollowZoomFactor = 1.6f;
    private const float FollowMaximumViewWidthFraction = 0.75f;
    private readonly GraphicsViewport viewport;
    private readonly List<SpriteDraw> sprites = new();
    private readonly TextureHandle playerTexture;

    public ScenePainter(nint parentHandle, RendererBackend backend, int pixelWidth, int pixelHeight)
        : this(parentHandle, backend, pixelWidth, pixelHeight, null)
    {
    }

    public ScenePainter(nint parentHandle, RendererBackend backend, int pixelWidth, int pixelHeight,
        TextureData? playerImage)
    {
        viewport = new GraphicsViewport(parentHandle, backend, pixelWidth, pixelHeight);
        try
        {
            playerTexture = playerImage is null ? default : viewport.CreateTexture(playerImage);
            viewport.ClearColor = new Vector4(0.04f, 0.06f, 0.09f, 1f);
        }
        catch
        {
            viewport.Dispose();
            throw;
        }
    }

    public string DeviceDescription => viewport.DeviceDescription;

    public event EventHandler<ViewportPointerEventArgs> PointerDown
    {
        add => viewport.PointerDown += value;
        remove => viewport.PointerDown -= value;
    }

    public void Resize(int pixelWidth, int pixelHeight) => viewport.Resize(pixelWidth, pixelHeight);

    public Vector2 ScreenToWorld(Vector2 pixel)
    {
        Camera2D camera = CreateCamera();
        return camera.ScreenToWorld(pixel, viewport.Width, viewport.Height);
    }

    /// <summary>Maps a pointer through the same camera used to draw the specified session.</summary>
    public Vector2 ScreenToWorld(Vector2 pixel, PlatformerSession session, bool followPlayer)
    {
        ArgumentNullException.ThrowIfNull(session);
        Camera2D camera = CreateCamera(session, followPlayer);
        return camera.ScreenToWorld(pixel, viewport.Width, viewport.Height);
    }

    public void Draw(PlatformerSession session) => Draw(session, followPlayer: false);

    /// <summary>Draws the scene, optionally following the active player within the level bounds.</summary>
    public void Draw(PlatformerSession session, bool followPlayer)
    {
        ArgumentNullException.ThrowIfNull(session);
        Level level = session.Level;
        Game? game = session.Game;
        sprites.Clear();

        AddBox(new Box(0, 0, Level.WorldWidth, Level.WorldHeight), new Vector4(0.10f, 0.14f, 0.21f, 1));
        foreach (Box platform in game?.Platforms ?? level.Platforms)
            AddBox(platform, new Vector4(0.34f, 0.43f, 0.56f, 1));
        foreach (Box hazard in game?.Hazards ?? level.Hazards)
            AddBox(hazard, new Vector4(0.85f, 0.25f, 0.30f, 1));
        foreach (Box checkpoint in game?.Checkpoints ?? level.Checkpoints)
            AddBox(checkpoint, new Vector4(0.61f, 0.49f, 0.90f, 1));
        foreach (Box coin in game?.RemainingCoins ?? level.Coins)
            AddBox(coin, new Vector4(1.00f, 0.76f, 0.16f, 1));
        AddBox(game?.Goal ?? level.Goal, new Vector4(0.20f, 0.72f, 0.47f, 1));
        Box player = game?.Player ?? level.SpawnBox();
        if (playerTexture.IsValid)
            AddSprite(player, playerTexture, Vector4.One);
        else
            AddBox(player, new Vector4(0.27f, 0.72f, 0.96f, 1));

        viewport.Render(CreateCamera(session, followPlayer), CollectionsMarshal.AsSpan(sprites));
    }

    private Camera2D CreateCamera() => CreateCamera(followPlayer: false, player: default);

    private Camera2D CreateCamera(PlatformerSession session, bool followPlayer)
    {
        Box player = session.Game?.Player ?? session.Level.SpawnBox();
        return CreateCamera(followPlayer, player);
    }

    private Camera2D CreateCamera(bool followPlayer, Box player)
    {
        float fitZoom = MathF.Min(viewport.Width / (float)Level.WorldWidth,
            viewport.Height / (float)Level.WorldHeight);
        if (!followPlayer)
            return new Camera2D(new Vector2(Level.WorldWidth * 0.5f, Level.WorldHeight * 0.5f), fitZoom);

        // Keep a useful horizontal margin even on unusually wide viewports. This guarantees
        // that follow mode scrolls through the level instead of fitting the whole scene.
        float zoom = MathF.Max(fitZoom * FollowZoomFactor,
            viewport.Width / (Level.WorldWidth * FollowMaximumViewWidthFraction));
        float halfViewWidth = MathF.Min(Level.WorldWidth * 0.5f, viewport.Width / (2 * zoom));
        float halfViewHeight = MathF.Min(Level.WorldHeight * 0.5f, viewport.Height / (2 * zoom));
        float playerCenterX = player.X + player.Width * 0.5f;
        float playerCenterY = player.Y + player.Height * 0.5f;
        float cameraX = Math.Clamp(playerCenterX, halfViewWidth, Level.WorldWidth - halfViewWidth);
        float cameraY = Math.Clamp(playerCenterY, halfViewHeight, Level.WorldHeight - halfViewHeight);
        return new Camera2D(new Vector2(cameraX, cameraY), zoom);
    }

    private void AddBox(Box box, Vector4 color) => AddSprite(box, viewport.WhiteTexture, color);

    private void AddSprite(Box box, TextureHandle texture, Vector4 color) => sprites.Add(SpriteDraw.Rectangle(
        texture, new Vector2(box.X + box.Width * 0.5f, box.Y + box.Height * 0.5f),
        new Vector2(box.Width, box.Height), color));

    public void Dispose() => viewport.Dispose();
}
