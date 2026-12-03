using System.Text.Json;
using System.Text.Json.Serialization;
using Engine2D.Core;

namespace Engine2D.Runtime;

/// <summary>A validated, project-relative description of a standalone Engine2D game.</summary>
public sealed class Engine2DWorkspace
{
    public const string ManifestName = "project.engine2d.json";
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters =
        {
            new JsonStringEnumConverter<GameKey2D>(allowIntegerValues: false),
            new JsonStringEnumConverter<PointerButton2D>(allowIntegerValues: false)
        }
    };

    private Engine2DWorkspace(string rootDirectory, Engine2DProjectSettings settings)
    {
        RootDirectory = Path.GetFullPath(rootDirectory);
        Settings = settings;
    }

    public string RootDirectory { get; }
    public Engine2DProjectSettings Settings { get; }
    public string ManifestPath => Path.Combine(RootDirectory, ManifestName);
    public string AssetRootPath => ResolveProjectPath(Settings.AssetRoot);
    public string StartupScenePath => GetScenePath(Settings.StartupScene);

    public InputActionMap2D CreateInputActionMap() => new(Settings.InputActions);

    public string ResolveAssetPath(string projectRelativePath)
    {
        string fullPath = ResolveProjectPath(projectRelativePath);
        string root = Path.GetFullPath(AssetRootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(root, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidDataException($"Asset path '{projectRelativePath}' must be inside assetRoot '{Settings.AssetRoot}'.");
        return fullPath;
    }

    public static Engine2DWorkspace Load(string projectDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        string root = Path.GetFullPath(projectDirectory);
        string manifest = Path.Combine(root, ManifestName);
        if (!File.Exists(manifest))
            throw new FileNotFoundException($"Could not find {ManifestName} in the project directory.", manifest);

        Engine2DProjectSettings? settings;
        try
        {
            settings = JsonSerializer.Deserialize<Engine2DProjectSettings>(File.ReadAllText(manifest), JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"The project manifest is invalid: {exception.Message}", exception);
        }

        if (settings is null) throw new InvalidDataException("The project manifest is empty.");
        var workspace = new Engine2DWorkspace(root, settings);
        WorkspaceValidationResult result = workspace.Validate();
        if (!result.IsValid) throw new InvalidDataException("The project is invalid:\n- " + string.Join("\n- ", result.Errors));
        return workspace;
    }

    /// <summary>Checks manifest, scene catalog, scene files, and referenced image assets without creating a window or GPU device.</summary>
    public WorkspaceValidationResult Validate()
    {
        var errors = new List<string>();
        Engine2DProjectSettings project = Settings;
        if (project.SchemaVersion != CurrentSchemaVersion)
            errors.Add($"Unsupported schemaVersion {project.SchemaVersion}; expected {CurrentSchemaVersion}.");
        if (string.IsNullOrWhiteSpace(project.Name) || project.Name.Length > 128) errors.Add("name is required and must be at most 128 characters.");
        if (string.IsNullOrWhiteSpace(project.StartupScene)) errors.Add("startupScene is required.");
        if (project.Scenes is null || project.Scenes.Count == 0) errors.Add("scenes must contain at least one scene.");
        if (project.InputActions is null) errors.Add("inputActions must be an object.");
        else
        {
            try { _ = CreateInputActionMap(); }
            catch (ArgumentException exception) { errors.Add($"inputActions: {exception.Message}"); }
        }
        if (project.Window is null) errors.Add("window settings are required.");
        else
        {
            if (string.IsNullOrWhiteSpace(project.Window.Title) || project.Window.Title.Length > 120) errors.Add("window.title is required and must be at most 120 characters.");
            if (project.Window.Width is < 320 or > 7680) errors.Add("window.width must be between 320 and 7680 pixels.");
            if (project.Window.Height is < 200 or > 4320) errors.Add("window.height must be between 200 and 4320 pixels.");
            if (project.Window.CloseOnEscape && project.InputActions?.Values.Any(binding =>
                    binding?.Keys?.Contains(GameKey2D.Escape) == true ||
                    binding?.VirtualKeys?.Contains(0x1B) == true) == true)
                errors.Add("Set window.closeOnEscape to false to use Escape in inputActions.");
        }
        if (project.Graphics is null) errors.Add("graphics settings are required.");
        else
        {
            if (!string.Equals(project.Graphics.Backend, nameof(Platformer.Graphics.RendererBackend.Direct3D11), StringComparison.Ordinal) &&
                !string.Equals(project.Graphics.Backend, nameof(Platformer.Graphics.RendererBackend.OpenGL), StringComparison.Ordinal))
                errors.Add("graphics.backend must be Direct3D11 or OpenGL.");
            float[]? color = project.Graphics.ClearColor;
            if (color is null || color.Length != 4)
            {
                errors.Add("graphics.clearColor must contain four RGBA channels.");
                color = [];
            }
            if (color.Any(channel => !IsUnit(channel)))
                errors.Add("graphics.clearColor channels must be finite values between 0 and 1.");
        }
        if (string.IsNullOrWhiteSpace(project.AssetRoot)) errors.Add("assetRoot is required.");
        else
        {
            ValidateRelativePath(project.AssetRoot, "assetRoot", errors);
            if (!IsUnderManifestRoot(project.AssetRoot, "Assets"))
                errors.Add("assetRoot must be 'Assets' or a directory beneath it.");
        }

        var sceneIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var decodedAssets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (project.Scenes is not null)
        {
            foreach (Engine2DSceneEntry? entry in project.Scenes)
            {
                if (entry is null) { errors.Add("The scene catalog contains a null entry."); continue; }
                if (string.IsNullOrWhiteSpace(entry.Id)) { errors.Add("Each scene requires an id."); continue; }
                if (!sceneIds.Add(entry.Id)) errors.Add($"Duplicate scene id '{entry.Id}'.");
                if (string.IsNullOrWhiteSpace(entry.Name)) errors.Add($"Scene '{entry.Id}' requires a name.");
                if (string.IsNullOrWhiteSpace(entry.Path)) { errors.Add($"Scene '{entry.Id}' requires a project-relative path."); continue; }
                if (!IsPathUnderRoot(entry.Path, "Scenes"))
                {
                    errors.Add($"Scene '{entry.Id}' path must be under Scenes/.");
                    continue;
                }
                string? path = ValidateFilePath(entry.Path, $"scene '{entry.Id}'", errors);
                if (path is not null) ValidateScene(path, entry.Id, decodedAssets, errors);
            }
        }
        if (!sceneIds.Contains(project.StartupScene)) errors.Add($"startupScene '{project.StartupScene}' is not in the scene catalog.");
        return new WorkspaceValidationResult(errors);
    }

    public string GetScenePath(string sceneId)
    {
        Engine2DSceneEntry entry = Settings.Scenes.SingleOrDefault(scene =>
            string.Equals(scene.Id, sceneId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"Scene '{sceneId}' is not present in the project catalog.");
        return ResolveProjectPath(entry.Path);
    }

    public string ResolveProjectPath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
            throw new InvalidDataException("Workspace content paths must be non-empty and project-relative.");
        string[] segments = relativePath.Replace('\\', '/').Split('/');
        if (segments.Any(segment => segment is "" or ".." or "." || segment.Contains(':') || segment.Any(char.IsControl) ||
                                    segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || segment.EndsWith(' ') || segment.EndsWith('.')))
            throw new InvalidDataException($"Workspace path '{relativePath}' contains a traversal or invalid path segment.");
        string fullPath = Path.GetFullPath(Path.Combine(RootDirectory, relativePath));
        string relative = Path.GetRelativePath(RootDirectory, fullPath);
        if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(relative))
            throw new InvalidDataException($"Workspace path '{relativePath}' escapes the project directory.");
        EnsureNoLinks(fullPath);
        return fullPath;
    }

    private void EnsureNoLinks(string fullPath)
    {
        string current = RootDirectory;
        string targetRelative = Path.GetRelativePath(RootDirectory, fullPath);
        foreach (string segment in targetRelative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (segment is "." or "") continue;
            current = Path.Combine(current, segment);
            FileSystemInfo? item = Directory.Exists(current) ? new DirectoryInfo(current) : File.Exists(current) ? new FileInfo(current) : null;
            if (item is not null && (item.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException($"Workspace path '{fullPath}' cannot use links or reparse points.");
        }
    }

    private void ValidateScene(string scenePath, string sceneId, HashSet<string> decodedAssets, List<string> errors)
    {
        try
        {
            Engine2D.Core.Scene2D scene = Engine2D.Core.Scene2D.Load(scenePath);
            foreach (Engine2D.Core.Entity2D entity in scene.Entities)
            {
                if (entity.Sprite is null || string.IsNullOrWhiteSpace(entity.Sprite.AssetPath)) continue;
                string? asset = ValidateFilePath(entity.Sprite.AssetPath, $"sprite on entity '{entity.Name}' in scene '{sceneId}'", errors);
                if (asset is not null)
                {
                    try
                    {
                        string resolvedAsset = ResolveAssetPath(entity.Sprite.AssetPath);
                        if (!decodedAssets.Contains(resolvedAsset))
                        {
                            _ = PngTextureLoader.Load(resolvedAsset);
                            decodedAssets.Add(resolvedAsset);
                        }
                    }
                    catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException or
                                                       System.Runtime.InteropServices.ExternalException or OutOfMemoryException)
                    {
                        errors.Add($"Sprite asset '{entity.Sprite.AssetPath}' in scene '{sceneId}' cannot be loaded: {exception.Message}");
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException or ArgumentException)
        {
            errors.Add($"Scene '{sceneId}' is invalid: {exception.Message}");
        }
    }

    private static bool IsUnderManifestRoot(string relativePath, string expectedRoot)
    {
        string normalized = relativePath.Replace('\\', '/');
        return !Path.IsPathRooted(relativePath) &&
            (string.Equals(normalized.TrimEnd('/'), expectedRoot, StringComparison.OrdinalIgnoreCase) ||
             normalized.StartsWith(expectedRoot + "/", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsPathUnderRoot(string relativePath, string expectedRoot) =>
        relativePath.Replace('\\', '/').StartsWith(expectedRoot + "/", StringComparison.OrdinalIgnoreCase) &&
        !Path.IsPathRooted(relativePath);

    private void ValidateRelativePath(string relativePath, string label, List<string> errors)
    {
        try { _ = ResolveProjectPath(relativePath); }
        catch (InvalidDataException exception) { errors.Add($"Invalid {label}: {exception.Message}"); }
    }

    private string? ValidateFilePath(string relativePath, string label, List<string> errors)
    {
        try
        {
            string fullPath = ResolveProjectPath(relativePath);
            if (!File.Exists(fullPath)) { errors.Add($"The {label} file '{relativePath}' does not exist."); return null; }
            return fullPath;
        }
        catch (InvalidDataException exception) { errors.Add($"Invalid {label} path: {exception.Message}"); return null; }
    }

    private static bool IsUnit(float value) => float.IsFinite(value) && value is >= 0 and <= 1;
}

public sealed class WorkspaceValidationResult(IReadOnlyList<string> errors)
{
    public IReadOnlyList<string> Errors { get; } = errors;
    public bool IsValid => Errors.Count == 0;
}

public sealed class Engine2DProjectSettings
{
    public int SchemaVersion { get; set; }
    public string Name { get; set; } = "";
    public string StartupScene { get; set; } = "";
    public List<Engine2DSceneEntry> Scenes { get; set; } = [];
    public string AssetRoot { get; set; } = "Assets";
    public Engine2DWindowSettings Window { get; set; } = new();
    public Engine2DGraphicsSettings Graphics { get; set; } = new();
    public Dictionary<string, InputActionBinding2D> InputActions { get; set; } = new(StringComparer.Ordinal);
}

public sealed class Engine2DSceneEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
}

public sealed class Engine2DWindowSettings
{
    public string Title { get; set; } = "";
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
    public bool CloseOnEscape { get; set; } = true;
}

public sealed class Engine2DGraphicsSettings
{
    public string Backend { get; set; } = "Direct3D11";
    public float[]? ClearColor { get; set; } = [0.02f, 0.03f, 0.05f, 1f];
}
