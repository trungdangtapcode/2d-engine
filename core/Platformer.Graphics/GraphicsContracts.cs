using System.Numerics;
using System.Runtime.InteropServices;

namespace Platformer.Graphics;

public enum RendererBackend { Direct3D11, OpenGL }
public enum TextureSampling { Nearest, Linear }

public readonly record struct TextureHandle(Guid Owner, int Id)
{
    public bool IsValid => Owner != Guid.Empty && Id > 0;
}

/// <summary>Top-to-bottom, tightly packed RGBA8 pixels.</summary>
public sealed record TextureData(int Width, int Height, byte[] Pixels)
{
    public static TextureData White { get; } = new(1, 1, [255, 255, 255, 255]);

    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Pixels);
        if (Width is < 1 or > 8192 || Height is < 1 or > 8192)
            throw new ArgumentOutOfRangeException(nameof(Width), "Texture dimensions must be between 1 and 8192.");
        if (Pixels.Length != checked(Width * Height * 4))
            throw new ArgumentException("RGBA data must contain exactly width × height × 4 bytes.");
    }
}

/// <summary>World coordinates use positive X right and positive Y down.</summary>
public readonly record struct Camera2D(Vector2 Position, float Zoom = 1)
{
    public Vector2 WorldToScreen(Vector2 world, int width, int height) =>
        (world - Position) * Zoom + new Vector2(width, height) * 0.5f;

    public Vector2 ScreenToWorld(Vector2 screen, int width, int height) =>
        (screen - new Vector2(width, height) * 0.5f) / (Zoom > 0 ? Zoom : 0.001f) + Position;
}

/// <summary>Position is the center; rotation is clockwise in radians. Array order is draw order.</summary>
public readonly record struct SpriteDraw(
    TextureHandle Texture,
    Vector2 Position,
    Vector2 Size,
    float Rotation,
    Vector4 Tint,
    Vector4 UV,
    TextureSampling Sampling = TextureSampling.Nearest)
{
    public static SpriteDraw Rectangle(TextureHandle whiteTexture, Vector2 center, Vector2 size, Vector4 color) =>
        new(whiteTexture, center, size, 0, color, new Vector4(0, 0, 1, 1));
}

[StructLayout(LayoutKind.Sequential)]
internal struct SpriteVertex(Vector2 position, Vector2 uv, Vector4 color)
{
    public Vector2 Position = position;
    public Vector2 UV = uv;
    public Vector4 Color = color;
}

internal static class SpriteGeometry
{
    public const int VerticesPerSprite = 6;

    public static void WriteQuad(in SpriteDraw sprite, in Camera2D camera, int width, int height, Span<SpriteVertex> target)
    {
        if (target.Length < 6) throw new ArgumentException("Six output vertices are required.", nameof(target));
        if (!float.IsFinite(sprite.Size.X) || !float.IsFinite(sprite.Size.Y) || sprite.Size.X <= 0 || sprite.Size.Y <= 0)
            throw new ArgumentOutOfRangeException(nameof(sprite), "Sprite dimensions must be finite and positive.");
        if (!float.IsFinite(sprite.Position.X) || !float.IsFinite(sprite.Position.Y))
            throw new ArgumentOutOfRangeException(nameof(sprite), "Sprite position must be finite.");
        if (!float.IsFinite(sprite.Rotation)) throw new ArgumentOutOfRangeException(nameof(sprite));
        if (!float.IsFinite(camera.Position.X) || !float.IsFinite(camera.Position.Y))
            throw new ArgumentOutOfRangeException(nameof(camera), "Camera position must be finite.");
        Vector4 uv = sprite.UV;
        if (!float.IsFinite(uv.X) || !float.IsFinite(uv.Y) || !float.IsFinite(uv.Z) || !float.IsFinite(uv.W) ||
            uv.X < 0 || uv.Y < 0 || uv.Z <= 0 || uv.W <= 0 || uv.X + uv.Z > 1 || uv.Y + uv.W > 1)
            throw new ArgumentOutOfRangeException(nameof(sprite), "UV rectangle must be a positive region inside the texture.");
        Vector4 tint = sprite.Tint;
        if (!float.IsFinite(tint.X) || !float.IsFinite(tint.Y) || !float.IsFinite(tint.Z) || !float.IsFinite(tint.W) ||
            tint.X is < 0 or > 1 || tint.Y is < 0 or > 1 || tint.Z is < 0 or > 1 || tint.W is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(sprite), "Tint channels must be finite values between zero and one.");
        float cos = MathF.Cos(sprite.Rotation), sin = MathF.Sin(sprite.Rotation);
        Vector2 half = sprite.Size * 0.5f;
        Span<Vector2> corners = stackalloc Vector2[4]
        {
            new(-half.X, -half.Y), new(half.X, -half.Y), new(half.X, half.Y), new(-half.X, half.Y)
        };
        Span<SpriteVertex> quad = stackalloc SpriteVertex[4];
        for (int i = 0; i < 4; i++)
        {
            Vector2 c = corners[i];
            Vector2 world = sprite.Position + new Vector2(c.X * cos - c.Y * sin, c.X * sin + c.Y * cos);
            Vector2 screen = camera.WorldToScreen(world, width, height);
            Vector2 clip = new(screen.X / width * 2 - 1, 1 - screen.Y / height * 2);
            Vector2 tex = new(uv.X + (i is 1 or 2 ? uv.Z : 0), uv.Y + (i >= 2 ? uv.W : 0));
            quad[i] = new(clip, tex, sprite.Tint);
        }
        target[0] = quad[0]; target[1] = quad[1]; target[2] = quad[2];
        target[3] = quad[0]; target[4] = quad[2]; target[5] = quad[3];
    }
}
