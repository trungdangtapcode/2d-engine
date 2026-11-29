using System.Reflection;
using System.Text.Json;

namespace Engine2D.Core;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GameScriptAttribute(string typeId) : Attribute
{
    public string Id { get; } = string.IsNullOrWhiteSpace(typeId)
        ? throw new ArgumentException("A stable script ID is required.", nameof(typeId)) : typeId;
}

[AttributeUsage(AttributeTargets.Property, Inherited = true)]
public sealed class ScenePropertyAttribute : Attribute
{
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public double Min { get; set; } = double.NegativeInfinity;
    public double Max { get; set; } = double.PositiveInfinity;
}

public sealed record ScenePropertyDescriptor(string Name, string DisplayName, string? Description, Type PropertyType, double? Min, double? Max);

public interface IGameScript
{
    void OnStart(GameContext context) { }
    void OnUpdate(GameContext context, float deltaTime) { }
    void OnStop(GameContext context) { }
}

/// <summary>Explicit allowlist of game-script types owned by the host.</summary>
public sealed class ScriptRegistry
{
    private readonly Dictionary<string, Func<IGameScript>> _factories;
    public IReadOnlyDictionary<string, Func<IGameScript>> Factories => _factories;

    public ScriptRegistry(IEnumerable<KeyValuePair<string, Func<IGameScript>>> factories)
    {
        ArgumentNullException.ThrowIfNull(factories);
        _factories = new(StringComparer.Ordinal);
        foreach ((string id, Func<IGameScript> factory) in factories)
        {
            if (string.IsNullOrWhiteSpace(id) || factory is null) throw new ArgumentException("Script IDs and factories are required.", nameof(factories));
            if (!_factories.TryAdd(id, factory)) throw new ArgumentException($"Duplicate script ID '{id}'.", nameof(factories));
        }
    }

    /// <summary>Discovers script types only in the explicitly supplied, host-owned assembly.</summary>
    public static ScriptRegistry FromAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        List<KeyValuePair<string, Func<IGameScript>>> factories = [];
        foreach (Type type in assembly.GetTypes())
        {
            GameScriptAttribute? attribute = type.GetCustomAttribute<GameScriptAttribute>();
            if (attribute is null) continue;
            if (type.IsAbstract || type.ContainsGenericParameters || !type.IsPublic && !type.IsNestedPublic ||
                !typeof(IGameScript).IsAssignableFrom(type) || type.GetConstructor(Type.EmptyTypes) is null)
                throw new InvalidOperationException($"Script '{type.FullName}' must be a public, non-abstract IGameScript with a public parameterless constructor.");
            factories.Add(new(attribute.Id, () => (IGameScript)Activator.CreateInstance(type)!));
        }
        return new ScriptRegistry(factories);
    }
}

public static class ScriptPropertyBinder
{
    private static readonly JsonSerializerOptions JsonOptions = SceneJson.CreateOptions();

    /// <summary>Returns the public fields a property inspector can present for a script type.</summary>
    public static IReadOnlyList<ScenePropertyDescriptor> GetProperties(Type scriptType)
    {
        ArgumentNullException.ThrowIfNull(scriptType);
        return DiscoverProperties(scriptType).Select(pair =>
        {
            ScenePropertyAttribute attribute = pair.Value.GetCustomAttribute<ScenePropertyAttribute>()!;
            return new ScenePropertyDescriptor(pair.Key, attribute.DisplayName ?? pair.Value.Name, attribute.Description,
                pair.Value.PropertyType,
                double.IsNegativeInfinity(attribute.Min) ? null : attribute.Min,
                double.IsPositiveInfinity(attribute.Max) ? null : attribute.Max);
        }).ToArray();
    }

    public static IReadOnlyList<string> Validate(Type scriptType, IReadOnlyDictionary<string, JsonElement> values)
    {
        ArgumentNullException.ThrowIfNull(scriptType);
        ArgumentNullException.ThrowIfNull(values);
        List<string> errors = [];
        Dictionary<string, PropertyInfo> properties = DiscoverProperties(scriptType);
        foreach ((string name, JsonElement value) in values)
        {
            if (!properties.TryGetValue(name, out PropertyInfo? property))
            {
                errors.Add($"'{name}' is not an exported [SceneProperty] on {scriptType.Name}.");
                continue;
            }
            ScenePropertyAttribute attribute = property.GetCustomAttribute<ScenePropertyAttribute>()!;
            try
            {
                object? parsed = value.Deserialize(property.PropertyType, JsonOptions);
                if (parsed is null && property.PropertyType.IsValueType && Nullable.GetUnderlyingType(property.PropertyType) is null)
                    throw new JsonException("A non-null value is required.");
                if (parsed is not null && !WithinRange(parsed, attribute, out string? rangeError))
                    errors.Add($"'{name}' {rangeError}");
            }
            catch (Exception exception) when (exception is JsonException or NotSupportedException or FormatException)
            {
                errors.Add($"'{name}' has an invalid value: {exception.Message}");
            }
        }
        return errors;
    }

    public static void Apply(IGameScript script, IReadOnlyDictionary<string, JsonElement> values)
    {
        ArgumentNullException.ThrowIfNull(script);
        IReadOnlyList<string> errors = Validate(script.GetType(), values);
        if (errors.Count != 0) throw new InvalidDataException("Invalid script properties:\n- " + string.Join("\n- ", errors));
        Dictionary<string, PropertyInfo> properties = DiscoverProperties(script.GetType());
        foreach ((string name, JsonElement value) in values)
            properties[name].SetValue(script, value.Deserialize(properties[name].PropertyType, JsonOptions));
    }

    private static Dictionary<string, PropertyInfo> DiscoverProperties(Type type)
    {
        Dictionary<string, PropertyInfo> result = new(StringComparer.Ordinal);
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetCustomAttribute<ScenePropertyAttribute>() is null) continue;
            if (!property.CanRead || property.SetMethod is null || !property.SetMethod.IsPublic || property.GetIndexParameters().Length != 0)
                throw new InvalidOperationException($"Exported property {type.Name}.{property.Name} must be a readable, writable, non-indexed public property.");
            if (!IsSupported(property.PropertyType))
                throw new InvalidOperationException($"Exported property {type.Name}.{property.Name} uses unsupported type {property.PropertyType.Name}.");
            if (!result.TryAdd(ToJsonName(property.Name), property))
                throw new InvalidOperationException($"Duplicate exported property name '{ToJsonName(property.Name)}' on {type.Name}.");
        }
        return result;
    }

    private static string ToJsonName(string value) => JsonNamingPolicy.CamelCase.ConvertName(value);
    private static bool IsSupported(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type == typeof(string) || type == typeof(bool) || type == typeof(int) || type == typeof(float) ||
            type == typeof(double) || type == typeof(System.Numerics.Vector2) || type.IsEnum;
    }

    private static bool WithinRange(object value, ScenePropertyAttribute attribute, out string? error)
    {
        error = null;
        if (value is not (int or float or double)) return true;
        double number = Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
        if (!double.IsFinite(number)) { error = "must be finite."; return false; }
        if (number < attribute.Min) { error = $"must be at least {attribute.Min}."; return false; }
        if (number > attribute.Max) { error = $"must be at most {attribute.Max}."; return false; }
        return true;
    }
}
