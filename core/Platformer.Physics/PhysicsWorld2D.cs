using System.Numerics;
using Box2D.NET;
using static Box2D.NET.B2Bodies;
using static Box2D.NET.B2Distances;
using static Box2D.NET.B2Geometries;
using static Box2D.NET.B2MathFunction;
using static Box2D.NET.B2Shapes;
using static Box2D.NET.B2Types;
using static Box2D.NET.B2Worlds;

namespace Platformer.Physics;

/// <summary>
/// Box2D.NET-backed rigid-body simulation. Public lengths are pixels, +Y points down,
/// and body positions identify collider centers. Every native operation must run on the
/// thread that created the world.
/// </summary>
public sealed class PhysicsWorld2D : IDisposable
{
    private readonly PhysicsWorldSettings2D _settings;
    private readonly int _ownerThread = Environment.CurrentManagedThreadId;
    private readonly B2WorldId _world;
    private readonly Dictionary<BodyId2D, Entry> _bodies = [];
    private int _nextId;
    private bool _disposed;

    public PhysicsWorld2D(PhysicsWorldSettings2D? settings = null)
    {
        _settings = settings ?? new PhysicsWorldSettings2D();
        if (!float.IsFinite(_settings.PixelsPerMeter) || _settings.PixelsPerMeter <= 0)
            throw new ArgumentOutOfRangeException(nameof(settings), "PixelsPerMeter must be finite and greater than zero.");
        if (!IsFinite(_settings.GravityPixelsPerSecondSquared) || _settings.Substeps is < 1 or > 32)
            throw new ArgumentOutOfRangeException(nameof(settings), "Gravity must be finite and Substeps must be between 1 and 32.");

        B2WorldDef definition = b2DefaultWorldDef();
        definition.gravity = ToPhysics(_settings.GravityPixelsPerSecondSquared);
        definition.workerCount = 1;
        _world = b2CreateWorld(definition);
    }

    public BodyId2D CreateBody(BodyDefinition2D definition)
    {
        VerifyUsable();
        ArgumentNullException.ThrowIfNull(definition);
        Validate(definition);

        B2BodyDef body = b2DefaultBodyDef();
        body.type = definition.Type switch
        {
            PhysicsBodyType2D.Static => B2BodyType.b2_staticBody,
            PhysicsBodyType2D.Kinematic => B2BodyType.b2_kinematicBody,
            _ => B2BodyType.b2_dynamicBody
        };
        body.position = ToPhysics(definition.Position);
        body.gravityScale = definition.GravityScale;
        body.motionLocks = new B2MotionLocks(false, false, definition.FixedRotation);
        body.isBullet = definition.Type == PhysicsBodyType2D.Dynamic;
        B2BodyId nativeBody = b2CreateBody(_world, body);

        B2ShapeDef shape = b2DefaultShapeDef();
        shape.isSensor = definition.IsSensor;
        shape.material.friction = definition.Friction;
        shape.material.restitution = definition.Restitution;
        shape.density = definition.Type == PhysicsBodyType2D.Dynamic ? definition.Density : 0;
        shape.filter = new B2Filter(definition.CollisionCategoryBits, definition.CollisionMaskBits,
            definition.CollisionGroupIndex);

        B2ShapeId nativeShape;
        if (definition.Shape == ColliderShape2D.Circle)
        {
            B2Circle circle = new() { center = new B2Vec2(0, 0), radius = definition.Radius / _settings.PixelsPerMeter };
            nativeShape = b2CreateCircleShape(nativeBody, shape, circle);
        }
        else if (definition.Shape == ColliderShape2D.Capsule)
        {
            float width = definition.Size.X / _settings.PixelsPerMeter;
            float height = definition.Size.Y / _settings.PixelsPerMeter;
            float radius = MathF.Min(width, height) * 0.5f;
            B2Vec2 a, b;
            if (height >= width)
            {
                float halfSegment = (height - width) * 0.5f;
                a = new B2Vec2(0, halfSegment);
                b = new B2Vec2(0, -halfSegment);
            }
            else
            {
                float halfSegment = (width - height) * 0.5f;
                a = new B2Vec2(-halfSegment, 0);
                b = new B2Vec2(halfSegment, 0);
            }
            nativeShape = b2CreateCapsuleShape(nativeBody, shape, new B2Capsule(a, b, radius));
        }
        else
        {
            B2Polygon polygon = b2MakeOffsetBox(
                definition.Size.X / (2 * _settings.PixelsPerMeter),
                definition.Size.Y / (2 * _settings.PixelsPerMeter),
                new B2Vec2(0, 0), b2MakeRot(0));
            nativeShape = b2CreatePolygonShape(nativeBody, shape, polygon);
        }

        BodyId2D id = new(++_nextId);
        Entry entry = new(nativeBody, nativeShape.index1, definition.Type, definition.Enabled);
        _bodies.Add(id, entry);
        if (!definition.Enabled) b2Body_Disable(nativeBody);
        return id;
    }

    public bool DestroyBody(BodyId2D id)
    {
        VerifyUsable();
        if (!_bodies.Remove(id, out Entry? entry)) return false;
        b2DestroyBody(entry.Native);
        return true;
    }

    public BodyState2D GetBodyState(BodyId2D id)
    {
        VerifyUsable();
        Entry entry = Require(id);
        B2Vec2 position = b2Body_GetPosition(entry.Native);
        B2Vec2 velocity = b2Body_GetLinearVelocity(entry.Native);
        float radians = b2Rot_GetAngle(b2Body_GetRotation(entry.Native));
        float angularVelocity = b2Body_GetAngularVelocity(entry.Native);
        float mass = b2Body_GetMass(entry.Native);
        return new(id, entry.Type, FromPhysics(position), -radians * (180 / MathF.PI), FromPhysics(velocity),
            -angularVelocity * (180 / MathF.PI), mass, entry.Enabled);
    }

    public void SetTransform(BodyId2D id, Vector2 position, float rotationDegrees = 0)
    {
        VerifyUsable(); RequireFinite(position, nameof(position));
        if (!float.IsFinite(rotationDegrees)) throw new ArgumentOutOfRangeException(nameof(rotationDegrees));
        Entry entry = Require(id);
        b2Body_SetTransform(entry.Native, ToPhysics(position), b2MakeRot(-rotationDegrees * MathF.PI / 180));
    }

    public void SetVelocity(BodyId2D id, Vector2 pixelsPerSecond)
    {
        VerifyUsable(); RequireFinite(pixelsPerSecond, nameof(pixelsPerSecond));
        b2Body_SetLinearVelocity(Require(id).Native, ToPhysics(pixelsPerSecond));
    }

    public void SetAngularVelocity(BodyId2D id, float degreesPerSecond)
    {
        VerifyUsable();
        if (!float.IsFinite(degreesPerSecond)) throw new ArgumentOutOfRangeException(nameof(degreesPerSecond));
        b2Body_SetAngularVelocity(Require(id).Native, -degreesPerSecond * MathF.PI / 180);
    }

    public void ApplyForce(BodyId2D id, Vector2 force)
    {
        VerifyUsable(); RequireFinite(force, nameof(force));
        b2Body_ApplyForceToCenter(Require(id).Native, ToPhysics(force), true);
    }

    public void ApplyImpulse(BodyId2D id, Vector2 impulse)
    {
        VerifyUsable(); RequireFinite(impulse, nameof(impulse));
        b2Body_ApplyLinearImpulseToCenter(Require(id).Native, ToPhysics(impulse), true);
    }

    public void SetEnabled(BodyId2D id, bool enabled)
    {
        VerifyUsable(); Entry entry = Require(id);
        if (entry.Enabled == enabled) return;
        if (enabled) b2Body_Enable(entry.Native); else b2Body_Disable(entry.Native);
        entry.Enabled = enabled;
    }

    /// <summary>Advance the simulation by the supplied fixed step in seconds.</summary>
    public void Step(float seconds)
    {
        VerifyUsable();
        if (!float.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (seconds > 0) b2World_Step(_world, seconds, _settings.Substeps);
    }

    /// <summary>Returns enabled bodies whose shapes overlap the supplied world-space rectangle.</summary>
    public IReadOnlyList<BodyId2D> QueryAabb(Platformer.Core.Box bounds)
    {
        VerifyUsable();
        if (!float.IsFinite(bounds.X) || !float.IsFinite(bounds.Y) || !float.IsFinite(bounds.Width) ||
            !float.IsFinite(bounds.Height) || bounds.Width <= 0 || bounds.Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(bounds));

        B2Polygon polygon = b2MakeOffsetBox(bounds.Width / (2 * _settings.PixelsPerMeter),
            bounds.Height / (2 * _settings.PixelsPerMeter),
            ToPhysics(new Vector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2)), b2MakeRot(0));
        B2Vec2[] vertices = new B2Vec2[polygon.count];
        for (int i = 0; i < polygon.count; i++) vertices[i] = polygon.vertices[i];
        B2ShapeProxy proxy = b2MakeOffsetProxy(vertices, polygon.count, polygon.radius, new B2Vec2(0, 0), b2MakeRot(0));
        var query = new Query();
        foreach ((BodyId2D id, Entry entry) in _bodies)
            if (entry.Enabled) query.ByShape.Add(entry.ShapeIndex, id);
        B2QueryFilter filter = new(ulong.MaxValue, ulong.MaxValue);
        b2World_OverlapShape(_world, ref proxy, filter, CollectOverlap, query);
        query.Results.Sort((left, right) => left.Value.CompareTo(right.Value));
        return query.Results;
    }

    public void Dispose()
    {
        if (_disposed) return;
        VerifyOwnerThread();
        b2DestroyWorld(_world);
        _bodies.Clear();
        _disposed = true;
    }

    private static bool CollectOverlap(B2ShapeId shape, object context)
    {
        if (context is Query query && query.ByShape.TryGetValue(shape.index1, out BodyId2D id))
            query.Results.Add(id);
        return true;
    }

    private Entry Require(BodyId2D id) => _bodies.TryGetValue(id, out Entry? entry)
        ? entry : throw new KeyNotFoundException($"Physics body {id.Value} does not exist in this world.");

    private void VerifyUsable()
    {
        VerifyOwnerThread(); ObjectDisposedException.ThrowIf(_disposed, this);
    }
    private void VerifyOwnerThread()
    {
        if (Environment.CurrentManagedThreadId != _ownerThread)
            throw new InvalidOperationException("PhysicsWorld2D must only be used on its creating thread.");
    }

    private B2Vec2 ToPhysics(Vector2 value) => new(value.X / _settings.PixelsPerMeter, -value.Y / _settings.PixelsPerMeter);
    private Vector2 FromPhysics(B2Vec2 value) => new(value.X * _settings.PixelsPerMeter, -value.Y * _settings.PixelsPerMeter);
    private static bool IsFinite(Vector2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y);
    private static void RequireFinite(Vector2 value, string name)
    {
        if (!IsFinite(value)) throw new ArgumentOutOfRangeException(name, "Vector components must be finite.");
    }

    private static void Validate(BodyDefinition2D definition)
    {
        RequireFinite(definition.Position, nameof(definition.Position));
        RequireFinite(definition.Size, nameof(definition.Size));
        if (!float.IsFinite(definition.Radius) || !float.IsFinite(definition.Density) ||
            !float.IsFinite(definition.Friction) || !float.IsFinite(definition.Restitution) ||
            !float.IsFinite(definition.GravityScale) || definition.Size.X <= 0 || definition.Size.Y <= 0 ||
            definition.Radius <= 0 || definition.Density < 0 || definition.Friction < 0 ||
            definition.Restitution < 0 || definition.Restitution > 1)
            throw new ArgumentOutOfRangeException(nameof(definition), "Body dimensions and material values are outside valid ranges.");
    }

    private sealed class Entry(B2BodyId native, int shapeIndex, PhysicsBodyType2D type, bool enabled)
    {
        public B2BodyId Native { get; } = native;
        public int ShapeIndex { get; } = shapeIndex;
        public PhysicsBodyType2D Type { get; } = type;
        public bool Enabled { get; set; } = enabled;
    }

    private sealed class Query
    {
        public Dictionary<int, BodyId2D> ByShape { get; } = [];
        public List<BodyId2D> Results { get; } = [];
    }
}
