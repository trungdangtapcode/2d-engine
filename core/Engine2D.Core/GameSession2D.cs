using System.Numerics;

namespace Engine2D.Core;

public sealed class GameSession2D : IDisposable
{
    private readonly Scene2D _authoredScene;
    private readonly IReadOnlyDictionary<string, Func<IGameScript>> _factories;
    private readonly Dictionary<string, ScriptInstance> _scripts = new(StringComparer.Ordinal);
    private readonly int _maxCatchUpSteps;
    private readonly float _fixedStepSeconds;
    private readonly int _ownerThread = Environment.CurrentManagedThreadId;
    private InputActionTracker2D _actions;
    private Box2DWorld2D _physics;
    private InputSnapshot _input = new();
    private readonly HashSet<GameKey2D> _pendingPressed = [];
    private readonly HashSet<GameKey2D> _pendingReleased = [];
    private readonly HashSet<int> _pendingVirtualPressed = [];
    private readonly HashSet<int> _pendingVirtualReleased = [];
    private PointerButton2D _pendingButtonsPressed;
    private PointerButton2D _pendingButtonsReleased;
    private float _accumulator;
    private bool _resetRequested;
    private bool _disposed;

    public Scene2D RuntimeScene { get; private set; }
    public float FixedStepSeconds => _fixedStepSeconds;
    public double DroppedTimeSeconds { get; private set; }

    public GameSession2D(Scene2D authoredScene, IReadOnlyDictionary<string, Func<IGameScript>> scriptFactories, int maxCatchUpSteps = 8)
        : this(authoredScene, scriptFactories, InputActionMap2D.Empty, maxCatchUpSteps) { }

    public GameSession2D(Scene2D authoredScene, IReadOnlyDictionary<string, Func<IGameScript>> scriptFactories,
        InputActionMap2D inputActions, int maxCatchUpSteps = 8)
    {
        ArgumentNullException.ThrowIfNull(authoredScene);
        ArgumentNullException.ThrowIfNull(scriptFactories);
        ArgumentNullException.ThrowIfNull(inputActions);
        if (maxCatchUpSteps is < 1 or > 120) throw new ArgumentOutOfRangeException(nameof(maxCatchUpSteps));
        IReadOnlyList<string> errors = authoredScene.Validate();
        if (errors.Count != 0) throw new InvalidDataException("Cannot start invalid scene:\n- " + string.Join("\n- ", errors));
        _authoredScene = authoredScene.DeepClone();
        _factories = scriptFactories;
        _actions = new InputActionTracker2D(inputActions);
        _maxCatchUpSteps = maxCatchUpSteps;
        _fixedStepSeconds = authoredScene.Physics.FixedStepSeconds;
        RuntimeScene = _authoredScene.DeepClone();
        _physics = CreatePhysics(RuntimeScene);
        try
        {
            PrepareScriptInstances();
            _physics.Step(RuntimeScene, 0);
            SyncCameraFollow();
        }
        catch
        {
            _physics.Dispose();
            throw;
        }
    }

    public void Advance(float elapsedSeconds, InputSnapshot input)
    {
        VerifyUsable();
        ArgumentNullException.ThrowIfNull(input);
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0) throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        BufferKeyEdges(_input.KeysDown, input.KeysDown, input.KeysPressed, input.KeysReleased,
            _pendingPressed, _pendingReleased);
        BufferKeyEdges(_input.VirtualKeysDown, input.VirtualKeysDown, input.VirtualKeysPressed, input.VirtualKeysReleased,
            _pendingVirtualPressed, _pendingVirtualReleased);
        PointerSnapshot2D pointer = input.Pointer;
        PointerButton2D previousButtons = _input.Pointer.ButtonsDown;
        _pendingButtonsPressed |= pointer.ButtonsPressed | (pointer.ButtonsDown & ~previousButtons);
        _pendingButtonsReleased |= pointer.ButtonsReleased | (previousButtons & ~pointer.ButtonsDown);
        _actions.Observe(input);
        _input = input.WithEdges(_pendingPressed, _pendingReleased, _pendingVirtualPressed, _pendingVirtualReleased,
            _pendingButtonsPressed, _pendingButtonsReleased, _actions.Snapshot());
        float acceptedTime = MathF.Min(elapsedSeconds, FixedStepSeconds * _maxCatchUpSteps);
        DroppedTimeSeconds += elapsedSeconds - acceptedTime;
        _accumulator += acceptedTime;
        int steps = 0;
        while (_accumulator >= FixedStepSeconds && steps < _maxCatchUpSteps)
        {
            _accumulator -= FixedStepSeconds;
            try { RunFixedStep(); }
            catch
            {
                try { Dispose(); } catch { }
                throw;
            }
            steps++;
            ClearInputEdges();
            _input = _input.WithoutEdges(_actions.Snapshot());
        }
        if (_accumulator >= FixedStepSeconds)
        {
            float kept = _accumulator % FixedStepSeconds;
            DroppedTimeSeconds += _accumulator - kept;
            _accumulator = kept;
        }
    }

    /// <summary>Replaces action bindings for subsequent updates, using the currently held controls as the baseline.</summary>
    public void SetInputActionMap(InputActionMap2D map)
    {
        VerifyUsable();
        ArgumentNullException.ThrowIfNull(map);
        _actions = new InputActionTracker2D(map);
        _actions.Observe(_input.WithoutEdges());
        _actions.ClearEdges();
    }

    /// <summary>Adds or replaces one action without changing other bindings or their pending transitions.</summary>
    public void RebindInputAction(string name, InputActionBinding2D controls)
    {
        VerifyUsable();
        _actions = _actions.Rebind(name, controls, _input);
    }

    public void Reset()
    {
        VerifyUsable();
        ResetCore();
    }

    private void ResetCore(bool preserveHeldInput = false)
    {
        _resetRequested = false;
        try { StopScripts(); }
        catch
        {
            _physics.Dispose();
            _disposed = true;
            throw;
        }
        _physics.Dispose();
        RuntimeScene = _authoredScene.DeepClone();
        _physics = CreatePhysics(RuntimeScene);
        try
        {
            PrepareScriptInstances();
            _physics.Step(RuntimeScene, 0);
            SyncCameraFollow();
        }
        catch
        {
            _physics.Dispose();
            _disposed = true;
            throw;
        }
        _resetRequested = false;
        _accumulator = 0;
        DroppedTimeSeconds = 0;
        if (!preserveHeldInput)
        {
            _input = new InputSnapshot();
            _actions.Reset();
        }
        ClearInputEdges();
    }

    public void Dispose()
    {
        if (_disposed) return;
        VerifyOwnerThread();
        try { StopScripts(); }
        finally
        {
            _physics.Dispose();
            _disposed = true;
        }
    }

    private void RunFixedStep()
    {
        SynchronizeScripts();
        foreach (Entity2D entity in RuntimeScene.Entities.ToArray())
        {
            if (!entity.Enabled || !ReferenceEquals(Find(entity.Id), entity) || !_scripts.TryGetValue(entity.Id, out ScriptInstance? instance)) continue;
            GameContext context = new(this, entity, _input, FixedStepSeconds);
            if (!instance.Started)
            {
                instance.Script.OnStart(context);
                instance.Started = true;
            }
            instance.Script.OnUpdate(context, FixedStepSeconds);
        }
        if (_resetRequested)
        {
            ResetCore(preserveHeldInput: true);
            return;
        }
        _physics.Step(RuntimeScene, FixedStepSeconds);
        SyncCameraFollow();
    }

    private void ClearInputEdges()
    {
        _pendingPressed.Clear();
        _pendingReleased.Clear();
        _pendingVirtualPressed.Clear();
        _pendingVirtualReleased.Clear();
        _pendingButtonsPressed = PointerButton2D.None;
        _pendingButtonsReleased = PointerButton2D.None;
        _actions.ClearEdges();
    }

    private static void BufferKeyEdges<TKey>(IReadOnlySet<TKey> previous, IReadOnlySet<TKey> current,
        IReadOnlySet<TKey> pressed, IReadOnlySet<TKey> released, HashSet<TKey> pendingPressed, HashSet<TKey> pendingReleased)
    {
        pendingPressed.UnionWith(pressed);
        pendingReleased.UnionWith(released);
        foreach (TKey key in current)
            if (!previous.Contains(key)) pendingPressed.Add(key);
        foreach (TKey key in previous)
            if (!current.Contains(key)) pendingReleased.Add(key);
    }

    private void SynchronizeScripts()
    {
        foreach (string stale in _scripts.Keys.Where(id => RuntimeScene.Entities.All(entity => entity.Id != id || !entity.Enabled || entity.Script is null)).ToArray())
            StopScript(stale);
        foreach (Entity2D entity in RuntimeScene.Entities)
        {
            if (!entity.Enabled || entity.Script is not { } attachment) continue;
            if (_scripts.TryGetValue(entity.Id, out ScriptInstance? current) && current.TypeId == attachment.TypeId) continue;
            StopScript(entity.Id);
            if (!_factories.TryGetValue(attachment.TypeId, out Func<IGameScript>? factory))
                throw new InvalidOperationException($"No game script is registered for type ID '{attachment.TypeId}'.");
            IGameScript script = factory() ?? throw new InvalidOperationException($"Factory for '{attachment.TypeId}' returned null.");
            ScriptPropertyBinder.Apply(script, attachment.Properties);
            _scripts.Add(entity.Id, new ScriptInstance(attachment.TypeId, script));
        }
    }

    private void PrepareScriptInstances()
    {
        foreach (Entity2D entity in RuntimeScene.Entities)
        {
            if (entity.Script is not { } attachment) continue;
            if (!_factories.TryGetValue(attachment.TypeId, out Func<IGameScript>? factory))
                throw new InvalidOperationException($"No game script is registered for type ID '{attachment.TypeId}'.");
            IGameScript script = factory() ?? throw new InvalidOperationException($"Factory for '{attachment.TypeId}' returned null.");
            ScriptPropertyBinder.Apply(script, attachment.Properties);
            _scripts.Add(entity.Id, new ScriptInstance(attachment.TypeId, script));
        }
    }

    private void StopScripts()
    {
        List<Exception> failures = [];
        foreach (string id in _scripts.Keys.ToArray())
        {
            try { StopScript(id); }
            catch (Exception exception) { failures.Add(exception); }
        }
        if (failures.Count != 0) throw new AggregateException("One or more game scripts failed while stopping.", failures);
    }

    private void StopScript(string id)
    {
        if (!_scripts.Remove(id, out ScriptInstance? instance) || !instance.Started) return;
        Entity2D? entity = Find(id);
        if (entity is not null) instance.Script.OnStop(new GameContext(this, entity, _input, FixedStepSeconds));
    }

    private void SyncCameraFollow()
    {
        foreach (Entity2D cameraEntity in RuntimeScene.Entities)
        {
            if (cameraEntity.Camera?.FollowEntityId is not { Length: > 0 } targetId) continue;
            Entity2D? target = Find(targetId);
            if (target is not null) cameraEntity.Position = target.Position + cameraEntity.Camera.FollowOffset;
        }
    }

    internal Entity2D? Find(string id) => RuntimeScene.Entities.FirstOrDefault(entity => entity.Id == id);
    internal void CreateEntity(Entity2D entity)
    {
        if (Find(entity.Id) is not null) throw new InvalidOperationException($"Entity ID '{entity.Id}' already exists.");
        RuntimeScene.Entities.Add(entity);
    }
    internal void DestroyEntity(string id)
    {
        try { StopScript(id); }
        finally { RuntimeScene.Entities.RemoveAll(entity => entity.Id == id); }
    }
    internal void ApplyForce(string id, Vector2 force) => _physics.ApplyForce(id, force);
    internal void ApplyImpulse(string id, Vector2 impulse) => _physics.ApplyImpulse(id, impulse);
    internal IReadOnlyList<PhysicsContact2D> GetContacts(string id) => _physics.GetContacts(id);
    internal IReadOnlyList<string> GetTriggerOverlaps(string id) => _physics.GetTriggerOverlaps(id);
    internal void Teleport(string id, Vector2 position, float rotationRadians)
    {
        if (!SceneMath.IsFinite(position) || !float.IsFinite(rotationRadians)) throw new ArgumentOutOfRangeException(nameof(position));
        Entity2D entity = Find(id) ?? throw new KeyNotFoundException($"Entity '{id}' does not exist.");
        entity.Position = position;
        entity.RotationRadians = rotationRadians;
        _physics.SetTransform(id, position, rotationRadians);
    }
    internal void RequestReset() => _resetRequested = true;
    internal IReadOnlyList<Entity2D> Overlaps(string? excludeEntityId)
    {
        List<Entity2D> result = [];
        Entity2D[] candidates = RuntimeScene.Entities.Where(entity => entity.Enabled && entity.Id != excludeEntityId &&
            (entity.BoxCollider is not null || entity.CircleCollider is not null)).ToArray();
        Entity2D? source = excludeEntityId is null ? null : Find(excludeEntityId);
        if (source is null || source.BoxCollider is null && source.CircleCollider is null) return result;
        foreach (Entity2D candidate in candidates)
            if (Intersects(source, candidate)) result.Add(candidate);
        return result;
    }
    internal void SetCameraFollow(string cameraId, string? targetId)
    {
        Entity2D? entity = Find(cameraId);
        if (entity?.Camera is null) throw new InvalidOperationException($"'{cameraId}' is not a camera entity.");
        if (targetId is not null && Find(targetId) is null) throw new KeyNotFoundException($"Entity '{targetId}' does not exist.");
        entity.Camera.FollowEntityId = targetId;
    }

    private static bool Intersects(Entity2D left, Entity2D right)
    {
        Vector2 leftOffset = left.BoxCollider?.Offset ?? left.CircleCollider?.Offset ?? Vector2.Zero;
        Vector2 rightOffset = right.BoxCollider?.Offset ?? right.CircleCollider?.Offset ?? Vector2.Zero;
        Vector2 a = left.Position + leftOffset, b = right.Position + rightOffset;
        bool leftCircle = left.CircleCollider is not null, rightCircle = right.CircleCollider is not null;
        if (leftCircle && rightCircle)
        {
            float sum = left.CircleCollider!.Radius + right.CircleCollider!.Radius;
            return Vector2.DistanceSquared(a, b) <= sum * sum;
        }
        Vector2 leftSize = left.BoxCollider?.Size ?? left.Size;
        Vector2 rightSize = right.BoxCollider?.Size ?? right.Size;
        if (!leftCircle && !rightCircle)
            return MathF.Abs(a.X - b.X) * 2 <= leftSize.X + rightSize.X && MathF.Abs(a.Y - b.Y) * 2 <= leftSize.Y + rightSize.Y;
        Entity2D circle = leftCircle ? left : right;
        Entity2D box = leftCircle ? right : left;
        Vector2 circleCenter = leftCircle ? a : b, boxCenter = leftCircle ? b : a;
        Vector2 boxSize = box.BoxCollider?.Size ?? box.Size;
        Vector2 closest = Vector2.Clamp(circleCenter, boxCenter - boxSize * .5f, boxCenter + boxSize * .5f);
        return Vector2.DistanceSquared(circleCenter, closest) <= circle.CircleCollider!.Radius * circle.CircleCollider.Radius;
    }

    private static Box2DWorld2D CreatePhysics(Scene2D scene) =>
        new(scene.Physics.Gravity, scene.Physics.PixelsPerMeter, scene.Physics.Substeps);
    private void VerifyUsable()
    {
        VerifyOwnerThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
    private void VerifyOwnerThread()
    {
        if (Environment.CurrentManagedThreadId != _ownerThread)
            throw new InvalidOperationException("GameSession2D must only be advanced and disposed on its creating thread.");
    }
    private sealed class ScriptInstance(string typeId, IGameScript script)
    {
        public string TypeId { get; } = typeId;
        public IGameScript Script { get; } = script;
        public bool Started { get; set; }
    }
}

public sealed class GameContext
{
    private readonly GameSession2D _session;
    public Entity2D Entity { get; }
    public Scene2D Scene => _session.RuntimeScene;
    public InputSnapshot Input { get; }
    public float DeltaTime { get; }

    internal GameContext(GameSession2D session, Entity2D entity, InputSnapshot input, float deltaTime)
    { _session = session; Entity = entity; Input = input; DeltaTime = deltaTime; }

    public Entity2D? Find(string id) => _session.Find(id);
    public Entity2D CreateEntity(string name)
    {
        Entity2D entity = new() { Name = string.IsNullOrWhiteSpace(name) ? "Entity" : name };
        _session.CreateEntity(entity);
        return entity;
    }
    public void DestroyEntity(string id) => _session.DestroyEntity(id);
    public void ApplyForce(Vector2 force) => _session.ApplyForce(Entity.Id, force);
    public void ApplyImpulse(Vector2 impulse) => _session.ApplyImpulse(Entity.Id, impulse);
    /// <summary>Returns the current Box2D contact manifold data for this body's solid fixture.</summary>
    public IReadOnlyList<PhysicsContact2D> GetContacts() => _session.GetContacts(Entity.Id);
    /// <summary>Returns exact current overlaps for this entity when its collider is a trigger.</summary>
    public IReadOnlyList<string> GetTriggerOverlaps() => _session.GetTriggerOverlaps(Entity.Id);
    public void Teleport(Vector2 position, float rotationRadians = 0) => _session.Teleport(Entity.Id, position, rotationRadians);
    /// <summary>Restarts from the authored scene after the current script-update phase finishes.</summary>
    public void RequestRestart() => _session.RequestReset();
    /// <summary>Replaces the session's action bindings for subsequent updates.</summary>
    public void SetInputActionMap(InputActionMap2D map) => _session.SetInputActionMap(map);
    /// <summary>Adds or replaces the bindings for one action for subsequent updates.</summary>
    public void RebindInputAction(string name, InputActionBinding2D controls) => _session.RebindInputAction(name, controls);
    public IReadOnlyList<Entity2D> Overlaps(string? excludeEntityId = null) => _session.Overlaps(excludeEntityId ?? Entity.Id);
    public void SetCameraFollow(string cameraEntityId, string? targetEntityId) => _session.SetCameraFollow(cameraEntityId, targetEntityId);
}
