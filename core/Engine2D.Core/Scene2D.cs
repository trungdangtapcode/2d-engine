using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Engine2D.Core;

public sealed class Scene2D
{
    public int SchemaVersion { get; set; } = 1;
    public string Name { get; set; } = "Untitled";
    public Vector2 Size { get; set; } = new(1280, 720);
    public string? ActiveCameraEntityId { get; set; }
    public PhysicsSettings2D Physics { get; set; } = new();
    public List<Entity2D> Entities { get; set; } = [];

    private static readonly JsonSerializerOptions JsonOptions = SceneJson.CreateOptions();

    public static Scene2D Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using FileStream stream = File.OpenRead(path);
        Scene2D scene = JsonSerializer.Deserialize<Scene2D>(stream, JsonOptions)
            ?? throw new InvalidDataException("The scene file contains no scene data.");
        IReadOnlyList<string> errors = scene.Validate();
        if (errors.Count != 0) throw new InvalidDataException("Invalid scene:\n- " + string.Join("\n- ", errors));
        return scene;
    }

    public void Save(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        IReadOnlyList<string> errors = Validate();
        if (errors.Count != 0) throw new InvalidOperationException("Cannot save invalid scene:\n- " + string.Join("\n- ", errors));
        string fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        string temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (FileStream stream = File.Create(temporary))
                JsonSerializer.Serialize(stream, this, JsonOptions);
            File.Move(temporary, fullPath, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public IReadOnlyList<string> Validate()
    {
        List<string> errors = [];
        if (SchemaVersion != 1) errors.Add($"Unsupported scene schema version {SchemaVersion}; expected 1.");
        if (string.IsNullOrWhiteSpace(Name)) errors.Add("Scene name is required.");
        if (!SceneMath.IsFinite(Size) || Size.X <= 0 || Size.Y <= 0) errors.Add("Scene size must be finite and positive.");
        if (Physics is null) errors.Add("Physics settings are required.");
        else errors.AddRange(Physics.Validate());
        if (Entities is null) { errors.Add("Entity list is required."); return errors; }
        HashSet<string> ids = new(StringComparer.Ordinal);
        foreach (Entity2D? entity in Entities)
        {
            if (entity is null) { errors.Add("Entity list contains a null entry."); continue; }
            string prefix = string.IsNullOrWhiteSpace(entity.Name) ? "Entity" : entity.Name;
            if (string.IsNullOrWhiteSpace(entity.Id)) errors.Add($"{prefix}: ID is required.");
            else if (!ids.Add(entity.Id)) errors.Add($"{prefix}: duplicate entity ID '{entity.Id}'.");
            if (!SceneMath.IsFinite(entity.Position) || !SceneMath.IsFinite(entity.Size) || entity.Size.X <= 0 || entity.Size.Y <= 0)
                errors.Add($"{prefix}: position must be finite and size must be finite and positive.");
            if (!float.IsFinite(entity.RotationRadians)) errors.Add($"{prefix}: rotation must be finite.");
            if (entity.Sprite is { } sprite)
            {
                if (!string.IsNullOrWhiteSpace(sprite.AssetPath) &&
                    (Path.IsPathRooted(sprite.AssetPath) || sprite.AssetPath.Replace('\\', '/').Split('/').Any(part => part == "..")))
                    errors.Add($"{prefix}: sprite asset path must stay inside the project.");
                if (!SceneMath.IsFinite(sprite.Tint) || sprite.Tint.X is < 0 or > 1 || sprite.Tint.Y is < 0 or > 1 || sprite.Tint.Z is < 0 or > 1 || sprite.Tint.W is < 0 or > 1)
                    errors.Add($"{prefix}: sprite tint channels must be finite and in [0,1].");
            }
            if (entity.Camera is { } camera && (!float.IsFinite(camera.Zoom) || camera.Zoom <= 0 || !SceneMath.IsFinite(camera.FollowOffset)))
                errors.Add($"{prefix}: camera zoom must be positive and camera offset finite.");
            if (entity.Camera?.FollowEntityId is { Length: > 0 } followId && !Entities.Any(candidate => candidate?.Id == followId))
                errors.Add($"{prefix}: camera follow target '{followId}' does not exist.");
            if (entity.Rigidbody is { } body)
            {
                if (!Enum.IsDefined(body.BodyType)) errors.Add($"{prefix}: rigidbody type is invalid.");
                if (!SceneMath.IsFinite(body.LinearVelocity) || !float.IsFinite(body.GravityScale) || body.GravityScale < 0 ||
                    !float.IsFinite(body.LinearDamping) || body.LinearDamping < 0)
                    errors.Add($"{prefix}: rigidbody values must be finite and non-negative where applicable.");
                if (body.BodyType == BodyType2D.Dynamic && entity.BoxCollider is null && entity.CircleCollider is null)
                    errors.Add($"{prefix}: dynamic rigidbodies need a box or circle collider.");
            }
            if (entity.BoxCollider is { } box)
            {
                if (box.Size is { } size && (!SceneMath.IsFinite(size) || size.X <= 0 || size.Y <= 0)) errors.Add($"{prefix}: box collider size must be positive.");
                errors.AddRange(box.Validate(prefix));
            }
            if (entity.CircleCollider is { } circle)
            {
                if (!float.IsFinite(circle.Radius) || circle.Radius <= 0) errors.Add($"{prefix}: circle collider radius must be positive.");
                errors.AddRange(circle.Validate(prefix));
            }
            if (entity.BoxCollider is not null && entity.CircleCollider is not null)
                errors.Add($"{prefix}: use one collider shape per entity.");
            if (entity.Rigidbody is null && (entity.BoxCollider is not null || entity.CircleCollider is not null))
                errors.Add($"{prefix}: a collider needs a rigidbody. Use a static body for fixed geometry and triggers.");
            if (entity.Script is { } script)
            {
                if (string.IsNullOrWhiteSpace(script.TypeId)) errors.Add($"{prefix}: script type ID is required.");
                if (script.Properties is null) errors.Add($"{prefix}: script properties cannot be null.");
            }
        }
        if (ActiveCameraEntityId is { Length: > 0 } cameraId &&
            !Entities.Any(entity => entity is { Enabled: true } && entity.Id == cameraId && entity.Camera is not null))
            errors.Add($"Active camera '{cameraId}' does not refer to an enabled camera entity.");
        return errors;
    }

    public Scene2D DeepClone() => JsonSerializer.Deserialize<Scene2D>(JsonSerializer.Serialize(this, JsonOptions), JsonOptions)!;
}

public sealed class Entity2D
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Entity";
    public bool Enabled { get; set; } = true;
    /// <summary>World-space center of the entity, in pixels. Positive Y points down.</summary>
    public Vector2 Position { get; set; }
    public Vector2 Size { get; set; } = new(32, 32);
    /// <summary>Clockwise radians in the scene's y-down coordinate system.</summary>
    public float RotationRadians { get; set; }
    public Sprite2D? Sprite { get; set; }
    public Camera2D? Camera { get; set; }
    public Rigidbody2D? Rigidbody { get; set; }
    public BoxCollider2D? BoxCollider { get; set; }
    public CircleCollider2D? CircleCollider { get; set; }
    public ScriptComponent? Script { get; set; }
}

public sealed class Sprite2D
{
    public string AssetPath { get; set; } = "";
    public Vector4 Tint { get; set; } = Vector4.One;
    public int Layer { get; set; }
}

public sealed class Camera2D
{
    public float Zoom { get; set; } = 1;
    public string? FollowEntityId { get; set; }
    public Vector2 FollowOffset { get; set; }
}

public sealed class PhysicsSettings2D
{
    public Vector2 Gravity { get; set; } = new(0, 900);
    public float PixelsPerMeter { get; set; } = 100;
    public float FixedStepSeconds { get; set; } = 1f / 60f;
    public int Substeps { get; set; } = 4;

    internal IEnumerable<string> Validate()
    {
        if (!SceneMath.IsFinite(Gravity)) yield return "Physics gravity must be finite.";
        if (!float.IsFinite(PixelsPerMeter) || PixelsPerMeter <= 0) yield return "Pixels per meter must be positive.";
        if (!float.IsFinite(FixedStepSeconds) || FixedStepSeconds <= 0 || FixedStepSeconds > 0.1f) yield return "Physics fixed step must be in (0, 0.1] seconds.";
        if (Substeps is < 1 or > 32) yield return "Physics substeps must be between 1 and 32.";
    }
}

public enum BodyType2D { Static, Kinematic, Dynamic }

public sealed class Rigidbody2D
{
    public BodyType2D BodyType { get; set; } = BodyType2D.Dynamic;
    public Vector2 LinearVelocity { get; set; }
    public float GravityScale { get; set; } = 1;
    public bool FixedRotation { get; set; }
    public float LinearDamping { get; set; }
}

public sealed class BoxCollider2D
{
    /// <summary>Null uses the entity size.</summary>
    public Vector2? Size { get; set; }
    public Vector2 Offset { get; set; }
    public bool IsTrigger { get; set; }
    public float Density { get; set; } = 1;
    public float Friction { get; set; } = 0.3f;
    public float Restitution { get; set; }
    internal IEnumerable<string> Validate(string entity) => SceneMath.ValidateMaterial(entity, Density, Friction, Restitution, Offset);
}

public sealed class CircleCollider2D
{
    public float Radius { get; set; } = 16;
    public Vector2 Offset { get; set; }
    public bool IsTrigger { get; set; }
    public float Density { get; set; } = 1;
    public float Friction { get; set; } = 0.3f;
    public float Restitution { get; set; }
    internal IEnumerable<string> Validate(string entity) => SceneMath.ValidateMaterial(entity, Density, Friction, Restitution, Offset);
}

public sealed class ScriptComponent
{
    public string TypeId { get; set; } = "";
    public Dictionary<string, JsonElement> Properties { get; set; } = new(StringComparer.Ordinal);
}

internal static class SceneMath
{
    internal static bool IsFinite(Vector2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y);
    internal static bool IsFinite(Vector4 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) && float.IsFinite(value.W);

    internal static IEnumerable<string> ValidateMaterial(string entity, float density, float friction, float restitution, Vector2 offset)
    {
        if (!IsFinite(offset)) yield return $"{entity}: collider offset must be finite.";
        if (!float.IsFinite(density) || density < 0 || !float.IsFinite(friction) || friction < 0 ||
            !float.IsFinite(restitution) || restitution is < 0 or > 1)
            yield return $"{entity}: collider density/friction must be non-negative and restitution must be in [0,1].";
    }
}

internal static class SceneJson
{
    internal static JsonSerializerOptions CreateOptions() => new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new Vector2Converter(), new Vector4Converter(), new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    private sealed class Vector2Converter : JsonConverter<Vector2>
    {
        public override Vector2 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using JsonDocument document = JsonDocument.ParseValue(ref reader);
            JsonElement root = document.RootElement;
            return new(root.GetProperty("x").GetSingle(), root.GetProperty("y").GetSingle());
        }
        public override void Write(Utf8JsonWriter writer, Vector2 value, JsonSerializerOptions options)
        { writer.WriteStartObject(); writer.WriteNumber("x", value.X); writer.WriteNumber("y", value.Y); writer.WriteEndObject(); }
    }

    private sealed class Vector4Converter : JsonConverter<Vector4>
    {
        public override Vector4 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using JsonDocument document = JsonDocument.ParseValue(ref reader);
            JsonElement root = document.RootElement;
            return new(root.GetProperty("x").GetSingle(), root.GetProperty("y").GetSingle(), root.GetProperty("z").GetSingle(), root.GetProperty("w").GetSingle());
        }
        public override void Write(Utf8JsonWriter writer, Vector4 value, JsonSerializerOptions options)
        { writer.WriteStartObject(); writer.WriteNumber("x", value.X); writer.WriteNumber("y", value.Y); writer.WriteNumber("z", value.Z); writer.WriteNumber("w", value.W); writer.WriteEndObject(); }
    }
}
