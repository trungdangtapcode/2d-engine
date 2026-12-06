using System.Drawing;
using System.Text.Json;
using System.Text.Json.Serialization;
using Platformer.Core;
using Platformer.Graphics;

namespace Platformer.Runtime;

public sealed record Workspace(string Title, int Width, int Height,
    RendererBackend Backend, Level Level, TextureData PlayerImage, bool FollowPlayer)
{
    public const string ManifestName = "project.platformer.json";
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static Workspace Load(string root)
    {
        using var stream = File.OpenRead(Resolve(root, ManifestName));
        Manifest manifest = JsonSerializer.Deserialize<Manifest>(stream, Json)
            ?? throw new InvalidDataException("The workspace manifest is empty.");
        if (manifest.Format != 1 || string.IsNullOrWhiteSpace(manifest.Title) || manifest.Title.Length > 120 ||
            manifest.Width is < 320 or > 4096 || manifest.Height is < 200 or > 4096)
            throw new InvalidDataException("Check the workspace format, title and window dimensions.");
        RendererBackend backend = manifest.Backend switch
        {
            "Direct3D11" => RendererBackend.Direct3D11,
            "OpenGL" => RendererBackend.OpenGL,
            _ => throw new InvalidDataException("Backend must be Direct3D11 or OpenGL.")
        };
        if (manifest.Scene is null || !manifest.Scene.StartsWith("Scenes/", StringComparison.Ordinal) ||
            !manifest.Scene.EndsWith(".level.json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The startup scene must be a .level.json file under Scenes/.");
        if (manifest.PlayerSprite is null || !manifest.PlayerSprite.StartsWith("Assets/", StringComparison.Ordinal) ||
            !manifest.PlayerSprite.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The player sprite must be a PNG under Assets/.");
        Level level = LevelFile.Load(Resolve(root, manifest.Scene));
        TextureData player = LoadPng(Resolve(root, manifest.PlayerSprite));
        return new Workspace(manifest.Title, manifest.Width, manifest.Height, backend, level, player, manifest.FollowPlayer);
    }

    private static string Resolve(string root, string relative)
    {
        string path = Path.GetFullPath(root);
        foreach (string segment in relative.Split('/'))
        {
            if (segment is "" or "." or ".." || segment.Contains('\\') ||
                segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                segment.EndsWith(' ') || segment.EndsWith('.'))
                throw new InvalidDataException($"Invalid workspace-relative path: {relative}");
            path = Path.Combine(path, segment);
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException($"Workspace files cannot use links: {relative}");
        }
        return path;
    }

    private static TextureData LoadPng(string path)
    {
        using var image = new Bitmap(path);
        if (image.RawFormat.Guid != System.Drawing.Imaging.ImageFormat.Png.Guid ||
            image.Width > 1024 || image.Height > 1024)
            throw new InvalidDataException("The player sprite must be a PNG at most 1024 pixels on each side.");
        var pixels = new byte[checked(image.Width * image.Height * 4)];
        int offset = 0;
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Color color = image.GetPixel(x, y);
                pixels[offset++] = color.R;
                pixels[offset++] = color.G;
                pixels[offset++] = color.B;
                pixels[offset++] = color.A;
            }
        }
        return new TextureData(image.Width, image.Height, pixels);
    }

    private sealed record Manifest(
        [property: JsonRequired] int Format,
        [property: JsonRequired] string Title,
        [property: JsonRequired] int Width,
        [property: JsonRequired] int Height,
        [property: JsonRequired] string Backend,
        [property: JsonRequired] string Scene,
        [property: JsonRequired] string PlayerSprite,
        bool FollowPlayer = true);
}
