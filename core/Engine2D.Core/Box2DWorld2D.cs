using System.Numerics;
using Box2D.NET;
using static Box2D.NET.B2Bodies;
using static Box2D.NET.B2Geometries;
using static Box2D.NET.B2MathFunction;
using static Box2D.NET.B2Shapes;
using static Box2D.NET.B2Types;
using static Box2D.NET.B2Worlds;

namespace Engine2D.Core;

/// <summary>
/// Owns a Box2D world for one game session. World lengths are authored in pixels and
/// +Y points down; Box2D uses metres and +Y up. All native calls stay on the creating thread.
/// </summary>
internal sealed class Box2DWorld2D : IDisposable
{
    private readonly float _pixelsPerMeter;
    private readonly int _substeps;
    private readonly int _ownerThread = Environment.CurrentManagedThreadId;
    private readonly B2WorldId _world;
    private readonly Dictionary<string, Entry> _bodies = new(StringComparer.Ordinal);
    private readonly Dictionary<int, string> _entityByShape = [];
    private readonly Dictionary<string, List<PendingOperation>> _pendingOperations = new(StringComparer.Ordinal);
    private bool _disposed;

    public Box2DWorld2D(Vector2 gravity, float pixelsPerMeter = 100, int substeps = 4)
    {
        RequireFinite(gravity, nameof(gravity));
        if (!float.IsFinite(pixelsPerMeter) || pixelsPerMeter <= 0)
            throw new ArgumentOutOfRangeException(nameof(pixelsPerMeter));
        if (substeps is < 1 or > 32)
            throw new ArgumentOutOfRangeException(nameof(substeps));

        _pixelsPerMeter = pixelsPerMeter;
        _substeps = substeps;
        B2WorldDef definition = b2DefaultWorldDef();
        definition.gravity = ToPhysics(gravity);
        definition.workerCount = 1;
        _world = b2CreateWorld(definition);
    }

    /// <summary>Synchronizes authored body definitions, steps Box2D, and writes body state back.</summary>
    public void Step(Scene2D scene, float fixedStepSeconds)
    {
        VerifyUsable();
        ArgumentNullException.ThrowIfNull(scene);
        if (!float.IsFinite(fixedStepSeconds) || fixedStepSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(fixedStepSeconds));

        HashSet<string> present = new(StringComparer.Ordinal);
        foreach (Entity2D entity in scene.Entities)
        {
            if (string.IsNullOrWhiteSpace(entity.Id))
                throw new InvalidOperationException("Physics entities require a non-empty stable ID.");
            if (!present.Add(entity.Id))
                throw new InvalidOperationException($"Duplicate entity ID '{entity.Id}' in physics scene.");

            if (!entity.Enabled || entity.Rigidbody is null ||
                (entity.BoxCollider is null && entity.CircleCollider is null))
            {
                Remove(entity.Id);
                continue;
            }

            EnsureBody(entity);
        }

        foreach (string staleId in _bodies.Keys.Where(id => !present.Contains(id)).ToArray())
            Remove(staleId);

        foreach (Entity2D entity in scene.Entities)
        {
            if (!entity.Enabled || entity.Rigidbody is null ||
                !_bodies.TryGetValue(entity.Id, out Entry? entry))
                continue;

            // Static and kinematic transforms are authored/script-driven. Dynamic transforms
            // are owned by Box2D once the body has been created.
            if (entity.Rigidbody.BodyType != BodyType2D.Dynamic &&
                (entity.Position != entry.LastPosition || entity.RotationRadians != entry.LastRotation))
            {
                b2Body_SetTransform(entry.Native, ToPhysics(entity.Position), b2MakeRot(-entity.RotationRadians));
                entry.LastPosition = entity.Position;
                entry.LastRotation = entity.RotationRadians;
            }

            // The Box2D state is authoritative after startup. Only push velocity when game
            // code changed the component since our previous write-back; this preserves
            // impulses/forces applied directly to the world and avoids waking sleepers.
            if (entity.Rigidbody.LinearVelocity != entry.LastVelocity)
            {
                b2Body_SetLinearVelocity(entry.Native, ToPhysics(entity.Rigidbody.LinearVelocity));
                entry.LastVelocity = entity.Rigidbody.LinearVelocity;
            }
            if (entity.Rigidbody.GravityScale != entry.LastGravityScale)
            {
                b2Body_SetGravityScale(entry.Native, entity.Rigidbody.GravityScale);
                entry.LastGravityScale = entity.Rigidbody.GravityScale;
            }
            if (entity.Rigidbody.LinearDamping != entry.LastLinearDamping)
            {
                b2Body_SetLinearDamping(entry.Native, entity.Rigidbody.LinearDamping);
                entry.LastLinearDamping = entity.Rigidbody.LinearDamping;
            }
        }

        // Apply game-script forces after all authored velocity changes have been copied to
        // Box2D. This preserves impulses when a script also sets LinearVelocity this tick.
        foreach ((string entityId, List<PendingOperation> operations) in _pendingOperations)
        {
            if (!_bodies.TryGetValue(entityId, out Entry? entry)) continue;
            foreach (PendingOperation operation in operations)
            {
                if (operation.IsImpulse)
                    b2Body_ApplyLinearImpulseToCenter(entry.Native, ToPhysics(operation.Value), true);
                else
                    b2Body_ApplyForceToCenter(entry.Native, ToPhysics(operation.Value), true);
            }
        }
        _pendingOperations.Clear();

        if (fixedStepSeconds > 0)
            b2World_Step(_world, fixedStepSeconds, _substeps);

        foreach (Entity2D entity in scene.Entities)
        {
            if (!entity.Enabled || entity.Rigidbody is null ||
                !_bodies.TryGetValue(entity.Id, out Entry? entry))
                continue;

            B2Vec2 position = b2Body_GetPosition(entry.Native);
            B2Vec2 velocity = b2Body_GetLinearVelocity(entry.Native);
            entity.Position = FromPhysics(position);
            entity.RotationRadians = -b2Rot_GetAngle(b2Body_GetRotation(entry.Native));
            entity.Rigidbody.LinearVelocity = FromPhysics(velocity);
            entry.LastPosition = entity.Position;
            entry.LastRotation = entity.RotationRadians;
            entry.LastVelocity = entity.Rigidbody.LinearVelocity;
        }
    }

    public void ApplyForce(string entityId, Vector2 force)
    {
        VerifyUsable();
        RequireFinite(force, nameof(force));
        QueueOperation(entityId, new PendingOperation(false, force));
    }

    public void ApplyImpulse(string entityId, Vector2 impulse)
    {
        VerifyUsable();
        RequireFinite(impulse, nameof(impulse));
        QueueOperation(entityId, new PendingOperation(true, impulse));
    }

    /// <summary>Teleports a physics body and updates the transform snapshot used for synchronization.</summary>
    public void SetTransform(string entityId, Vector2 position, float rotationRadians)
    {
        VerifyUsable();
        RequireFinite(position, nameof(position));
        if (!float.IsFinite(rotationRadians)) throw new ArgumentOutOfRangeException(nameof(rotationRadians));
        Entry entry = Require(entityId);
        b2Body_SetTransform(entry.Native, ToPhysics(position), b2MakeRot(-rotationRadians));
        entry.LastPosition = position;
        entry.LastRotation = rotationRadians;
    }

    /// <summary>Returns exact Box2D contact manifold normals for the entity's current contacts.</summary>
    public IReadOnlyList<PhysicsContact2D> GetContacts(string entityId)
    {
        VerifyUsable();
        Entry entry = Require(entityId);
        int capacity = b2Shape_GetContactCapacity(entry.Shape);
        if (capacity <= 0) return [];

        B2ContactData[] data = new B2ContactData[capacity];
        int count = b2Shape_GetContactData(entry.Shape, data, capacity);
        List<PhysicsContact2D> result = new(count);
        for (int i = 0; i < count; i++)
        {
            B2ContactData contact = data[i];
            bool isA = contact.shapeIdA.index1 == entry.Shape.index1 &&
                contact.shapeIdA.world0 == entry.Shape.world0 &&
                contact.shapeIdA.generation == entry.Shape.generation;
            B2ShapeId otherShape = isA ? contact.shapeIdB : contact.shapeIdA;
            if (!_entityByShape.TryGetValue(otherShape.index1, out string? otherEntity) || otherEntity == entityId)
                continue;

            B2Vec2 normal = contact.manifold.normal;
            // Box2D reports A-to-B in y-up coordinates. Convert to engine y-down and
            // orient the result from the queried entity toward the other entity.
            Vector2 towardOther = new(normal.X, -normal.Y);
            if (!isA) towardOther = -towardOther;
            result.Add(new PhysicsContact2D(otherEntity, towardOther));
        }
        return result;
    }

    /// <summary>Returns exact current overlaps when this entity's fixture is a trigger/sensor.</summary>
    public IReadOnlyList<string> GetTriggerOverlaps(string entityId)
    {
        VerifyUsable();
        Entry entry = Require(entityId);
        int capacity = b2Shape_GetSensorCapacity(entry.Shape);
        if (capacity <= 0) return [];

        B2ShapeId[] overlappingShapes = new B2ShapeId[capacity];
        int count = b2Shape_GetSensorData(entry.Shape, overlappingShapes, capacity);
        List<string> result = new(count);
        for (int i = 0; i < count; i++)
            if (_entityByShape.TryGetValue(overlappingShapes[i].index1, out string? otherEntity) && otherEntity != entityId)
                result.Add(otherEntity);
        return result;
    }

    public void Dispose()
    {
        if (_disposed) return;
        VerifyOwnerThread();
        b2DestroyWorld(_world);
        _bodies.Clear();
        _disposed = true;
    }

    private void EnsureBody(Entity2D entity)
    {
        Rigidbody2D rigidbody = entity.Rigidbody!;
        ColliderSignature signature = MakeSignature(entity, rigidbody);
        if (_bodies.TryGetValue(entity.Id, out Entry? existing) && existing.Signature == signature)
            return;

        Remove(entity.Id, clearPending: false);
        Validate(entity, rigidbody);

        B2BodyDef body = b2DefaultBodyDef();
        body.type = rigidbody.BodyType switch
        {
            BodyType2D.Static => B2BodyType.b2_staticBody,
            BodyType2D.Kinematic => B2BodyType.b2_kinematicBody,
            BodyType2D.Dynamic => B2BodyType.b2_dynamicBody,
            _ => throw new ArgumentOutOfRangeException(nameof(rigidbody.BodyType))
        };
        body.position = ToPhysics(entity.Position);
        body.rotation = b2MakeRot(-entity.RotationRadians);
        body.linearVelocity = ToPhysics(rigidbody.LinearVelocity);
        body.gravityScale = rigidbody.GravityScale;
        body.linearDamping = rigidbody.LinearDamping;
        body.motionLocks = new B2MotionLocks(false, false, rigidbody.FixedRotation);
        body.isBullet = rigidbody.BodyType == BodyType2D.Dynamic;
        B2BodyId nativeBody = b2CreateBody(_world, body);

        B2ShapeDef shape = b2DefaultShapeDef();
        shape.isSensor = entity.BoxCollider?.IsTrigger ?? entity.CircleCollider!.IsTrigger;
        // Box2D requires sensor events to be enabled on both the sensor fixture and
        // potential visitor fixtures for b2Shape_GetSensorData to report overlaps.
        shape.enableSensorEvents = true;
        shape.material.friction = entity.BoxCollider?.Friction ?? entity.CircleCollider!.Friction;
        shape.material.restitution = entity.BoxCollider?.Restitution ?? entity.CircleCollider!.Restitution;
        float density = entity.BoxCollider?.Density ?? entity.CircleCollider!.Density;
        shape.density = rigidbody.BodyType == BodyType2D.Dynamic ? density : 0;

        B2ShapeId nativeShape;
        if (entity.CircleCollider is CircleCollider2D circleCollider)
        {
            B2Circle circle = new()
            {
                center = ToPhysics(circleCollider.Offset),
                radius = circleCollider.Radius / _pixelsPerMeter
            };
            nativeShape = b2CreateCircleShape(nativeBody, shape, circle);
        }
        else
        {
            BoxCollider2D boxCollider = entity.BoxCollider!;
            Vector2 size = boxCollider.Size ?? entity.Size;
            B2Polygon polygon = b2MakeOffsetBox(
                size.X / (2 * _pixelsPerMeter),
                size.Y / (2 * _pixelsPerMeter),
                ToPhysics(boxCollider.Offset),
                b2MakeRot(0));
            nativeShape = b2CreatePolygonShape(nativeBody, shape, polygon);
        }

        Entry created = new(nativeBody, nativeShape, signature)
        {
            LastPosition = entity.Position,
            LastRotation = entity.RotationRadians,
            LastVelocity = rigidbody.LinearVelocity,
            LastGravityScale = rigidbody.GravityScale,
            LastLinearDamping = rigidbody.LinearDamping
        };
        _bodies.Add(entity.Id, created);
        _entityByShape[nativeShape.index1] = entity.Id;
    }

    private static ColliderSignature MakeSignature(Entity2D entity, Rigidbody2D body)
    {
        BoxCollider2D? box = entity.BoxCollider;
        CircleCollider2D? circle = entity.CircleCollider;
        Vector2 size = box?.Size ?? entity.Size;
        Vector2 offset = box?.Offset ?? circle?.Offset ?? Vector2.Zero;
        return new ColliderSignature(
            body.BodyType,
            body.FixedRotation,
            box is not null,
            box?.IsTrigger ?? circle?.IsTrigger ?? false,
            size,
            circle?.Radius ?? 0,
            offset,
            box?.Density ?? circle?.Density ?? 0,
            box?.Friction ?? circle?.Friction ?? 0,
            box?.Restitution ?? circle?.Restitution ?? 0);
    }

    private static void Validate(Entity2D entity, Rigidbody2D body)
    {
        RequireFinite(entity.Position, nameof(entity.Position));
        RequireFinite(entity.Size, nameof(entity.Size));
        RequireFinite(body.LinearVelocity, nameof(body.LinearVelocity));
        if (!float.IsFinite(entity.RotationRadians) || !float.IsFinite(body.GravityScale) ||
            !float.IsFinite(body.LinearDamping) || body.LinearDamping < 0)
            throw new ArgumentOutOfRangeException(nameof(body), "Rigid body values must be finite and non-negative where applicable.");

        if (entity.BoxCollider is BoxCollider2D box)
        {
            Vector2 size = box.Size ?? entity.Size;
            RequireFinite(size, nameof(box.Size));
            RequireFinite(box.Offset, nameof(box.Offset));
            ValidateMaterial(box.Density, box.Friction, box.Restitution);
            if (size.X <= 0 || size.Y <= 0)
                throw new ArgumentOutOfRangeException(nameof(box.Size), "Box dimensions must be greater than zero.");
        }
        if (entity.CircleCollider is CircleCollider2D circle)
        {
            RequireFinite(circle.Offset, nameof(circle.Offset));
            ValidateMaterial(circle.Density, circle.Friction, circle.Restitution);
            if (!float.IsFinite(circle.Radius) || circle.Radius <= 0)
                throw new ArgumentOutOfRangeException(nameof(circle.Radius), "Circle radius must be finite and greater than zero.");
        }
    }

    private static void ValidateMaterial(float density, float friction, float restitution)
    {
        if (!float.IsFinite(density) || density < 0 || !float.IsFinite(friction) || friction < 0 ||
            !float.IsFinite(restitution) || restitution is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(density), "Collider material values are outside valid ranges.");
    }

    private void Remove(string entityId, bool clearPending = true)
    {
        if (clearPending) _pendingOperations.Remove(entityId);
        if (_bodies.Remove(entityId, out Entry? entry))
        {
            _entityByShape.Remove(entry.Shape.index1);
            b2DestroyBody(entry.Native);
        }
    }

    private Entry Require(string entityId) => _bodies.TryGetValue(entityId, out Entry? entry)
        ? entry
        : throw new KeyNotFoundException($"Entity '{entityId}' has no active physics body.");

    private void QueueOperation(string entityId, PendingOperation operation)
    {
        _ = Require(entityId);
        if (!_pendingOperations.TryGetValue(entityId, out List<PendingOperation>? operations))
            _pendingOperations.Add(entityId, operations = []);
        operations.Add(operation);
    }

    private B2Vec2 ToPhysics(Vector2 pixels) => new(pixels.X / _pixelsPerMeter, -pixels.Y / _pixelsPerMeter);
    private Vector2 FromPhysics(B2Vec2 metres) => new(metres.X * _pixelsPerMeter, -metres.Y * _pixelsPerMeter);

    private static void RequireFinite(Vector2 value, string name)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
            throw new ArgumentOutOfRangeException(name, "Vector components must be finite.");
    }

    private void VerifyUsable()
    {
        VerifyOwnerThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private void VerifyOwnerThread()
    {
        if (Environment.CurrentManagedThreadId != _ownerThread)
            throw new InvalidOperationException("Box2DWorld2D must only be used on its creating thread.");
    }

    private sealed class Entry(B2BodyId native, B2ShapeId shape, ColliderSignature signature)
    {
        public B2BodyId Native { get; } = native;
        public B2ShapeId Shape { get; } = shape;
        public ColliderSignature Signature { get; } = signature;
        public Vector2 LastPosition { get; set; }
        public float LastRotation { get; set; }
        public Vector2 LastVelocity { get; set; }
        public float LastGravityScale { get; set; }
        public float LastLinearDamping { get; set; }
    }

    private readonly record struct PendingOperation(bool IsImpulse, Vector2 Value);

    private readonly record struct ColliderSignature(
        BodyType2D BodyType,
        bool FixedRotation,
        bool IsBox,
        bool IsTrigger,
        Vector2 Size,
        float Radius,
        Vector2 Offset,
        float Density,
        float Friction,
        float Restitution);
}

/// <summary>A current contact and its normal pointing from this entity toward the other entity.</summary>
public readonly record struct PhysicsContact2D(string OtherEntityId, Vector2 NormalTowardOther);
