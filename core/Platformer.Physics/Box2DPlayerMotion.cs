using System.Numerics;
using System.Runtime.InteropServices;
using Box2D.NET;
using Platformer.Core;
using static Box2D.NET.B2Bodies;
using static Box2D.NET.B2Geometries;
using static Box2D.NET.B2MathFunction;
using static Box2D.NET.B2Movers;
using static Box2D.NET.B2Shapes;
using static Box2D.NET.B2Types;
using static Box2D.NET.B2Worlds;

namespace Platformer.Physics;

/// <summary>
/// Character-motion adapter for the coursework platformer. Static level rectangles are
/// Box2D polygon shapes; the player is a swept capsule solved by Box2D.NET's mover API.
/// This keeps jump/acceleration/game rules in Platformer.Core while replacing its AABB
/// movement solver. Coordinates use pixels and +Y-down, as in the Core game.
/// </summary>
public sealed class Box2DPlayerMotion : IPlayerMotion
{
    public const float DefaultPixelsPerMeter = 64;
    private const float GroundNormal = 0.7f;
    private const int SolveIterations = 5;
    private const int Substeps = 4;
    private readonly int _ownerThread = Environment.CurrentManagedThreadId;
    private readonly float _pixelsPerMeter;
    private readonly B2WorldId _world;
    private bool _disposed;

    public Box2DPlayerMotion(IReadOnlyList<Box> solids, float pixelsPerMeter = DefaultPixelsPerMeter)
    {
        ArgumentNullException.ThrowIfNull(solids);
        if (!float.IsFinite(pixelsPerMeter) || pixelsPerMeter <= 0)
            throw new ArgumentOutOfRangeException(nameof(pixelsPerMeter));
        _pixelsPerMeter = pixelsPerMeter;
        B2WorldDef worldDef = b2DefaultWorldDef();
        worldDef.gravity = new B2Vec2(0, 0); // Core applies the platformer gravity exactly once.
        worldDef.workerCount = 1;
        _world = b2CreateWorld(worldDef);
        try
        {
            foreach (Box box in solids)
            {
                ValidateBox(box);
                B2BodyDef bodyDef = b2DefaultBodyDef();
                bodyDef.type = B2BodyType.b2_staticBody;
                bodyDef.position = ToPhysics(new Vector2(box.X + box.Width / 2, box.Y + box.Height / 2));
                B2BodyId body = b2CreateBody(_world, bodyDef);
                B2ShapeDef shapeDef = b2DefaultShapeDef();
                shapeDef.material.friction = 0.6f;
                B2Polygon polygon = b2MakeOffsetBox(box.Width / (2 * _pixelsPerMeter),
                    box.Height / (2 * _pixelsPerMeter), new B2Vec2(0, 0), b2MakeRot(0));
                _ = b2CreatePolygonShape(body, shapeDef, polygon);
            }

            // Match Platformer.Core's original world-edge clamp and top stop without
            // inserting visible/serialized level objects. The bottom remains open so
            // falling off the level still drives the existing life/respawn rules.
            AddBoundary(new Box(-1, -500, 2, Level.WorldHeight + 1000));
            AddBoundary(new Box(Level.WorldWidth - 0.32f, -500, 2, Level.WorldHeight + 1000));
            AddBoundary(new Box(0, -1, Level.WorldWidth, 2));
        }
        catch
        {
            b2DestroyWorld(_world);
            throw;
        }
    }

    private void AddBoundary(Box box)
    {
        B2BodyDef bodyDef = b2DefaultBodyDef();
        bodyDef.type = B2BodyType.b2_staticBody;
        bodyDef.position = ToPhysics(new Vector2(box.X + box.Width / 2, box.Y + box.Height / 2));
        B2BodyId body = b2CreateBody(_world, bodyDef);
        B2ShapeDef shapeDef = b2DefaultShapeDef();
        B2Polygon polygon = b2MakeOffsetBox(box.Width / (2 * _pixelsPerMeter),
            box.Height / (2 * _pixelsPerMeter), new B2Vec2(0, 0), b2MakeRot(0));
        _ = b2CreatePolygonShape(body, shapeDef, polygon);
    }

    public PlayerMotionResult Move(Box player, float velocityX, float velocityY, float seconds)
    {
        VerifyUsable();
        ValidateBox(player);
        if (!float.IsFinite(velocityX) || !float.IsFinite(velocityY) || !float.IsFinite(seconds) || seconds < 0)
            throw new ArgumentOutOfRangeException(nameof(seconds), "Velocity and duration must be finite; duration cannot be negative.");
        if (seconds == 0) return new(player, velocityX, velocityY, false);

        float diameter = MathF.Min(player.Width, player.Height);
        float radius = diameter / (2 * _pixelsPerMeter);
        if (radius <= 0.01f)
            throw new ArgumentOutOfRangeException(nameof(player), "Box2D.NET's capsule mover needs a radius greater than 0.64 pixels at the default scale.");

        B2Vec2 center = ToPhysics(new Vector2(player.X + player.Width / 2, player.Y + player.Height / 2));
        float halfSegment = MathF.Max(0, (player.Height - diameter) / (2 * _pixelsPerMeter));
        B2Capsule initialCapsule = new(
            center + new B2Vec2(0, halfSegment),
            center - new B2Vec2(0, halfSegment), radius);
        B2QueryFilter filter = new(1, ulong.MaxValue);
        var planes = new List<B2CollisionPlane>(8);
        var context = new PlaneCollection(planes);
        B2Vec2 desired = ToPhysics(new Vector2(velocityX * seconds, velocityY * seconds));
        B2Vec2 offset = new(0, 0);

        for (int iteration = 0; iteration < SolveIterations; iteration++)
        {
            B2Capsule capsule = new(initialCapsule.center1 + offset, initialCapsule.center2 + offset, radius);
            planes.Clear();
            b2World_CollideMover(_world, capsule, filter, CollectPlane, context);
            B2Vec2 requested = desired - offset;
            B2PlaneSolverResult solved = b2SolvePlanes(requested, CollectionsMarshal.AsSpan(planes), planes.Count);
            float fraction = b2World_CastMover(_world, capsule, solved.translation, filter);
            B2Vec2 step = solved.translation * Math.Clamp(fraction, 0, 1);
            offset += step;
            if (step.X * step.X + step.Y * step.Y < 0.000001f || fraction >= 1) break;
        }

        bool grounded = planes.Any(plane => plane.plane.normal.Y >= GroundNormal);
        // Probe just below the resolved capsule so exact resting contact stays grounded.
        if (velocityY >= 0 && !grounded)
        {
            B2Vec2 probeOffset = ToPhysics(new Vector2(0, 2));
            B2Capsule probe = new(initialCapsule.center1 + offset + probeOffset,
                initialCapsule.center2 + offset + probeOffset, radius);
            var probePlanes = new List<B2CollisionPlane>(4);
            b2World_CollideMover(_world, probe, filter, CollectPlane, new PlaneCollection(probePlanes));
            grounded = probePlanes.Any(plane => plane.plane.normal.Y >= GroundNormal);
        }

        Vector2 displacement = FromPhysics(offset);
        Vector2 resultingVelocity = new(velocityX, velocityY);
        if (planes.Count > 0)
        {
            B2Vec2 clipped = b2ClipVector(ToPhysics(resultingVelocity), CollectionsMarshal.AsSpan(planes), planes.Count);
            resultingVelocity = FromPhysics(clipped);
        }
        if (grounded && resultingVelocity.Y > 0) resultingVelocity.Y = 0;
        return new(new Box(player.X + displacement.X, player.Y + displacement.Y, player.Width, player.Height),
            resultingVelocity.X, resultingVelocity.Y, grounded);
    }

    public void Dispose()
    {
        if (_disposed) return;
        VerifyOwnerThread();
        b2DestroyWorld(_world);
        _disposed = true;
    }

    private B2Vec2 ToPhysics(Vector2 pixels) => new(pixels.X / _pixelsPerMeter, -pixels.Y / _pixelsPerMeter);
    private Vector2 FromPhysics(B2Vec2 meters) => new(meters.X * _pixelsPerMeter, -meters.Y * _pixelsPerMeter);
    private static bool CollectPlane(B2ShapeId shapeId, ref B2PlaneResult result, object context)
    {
        if (context is PlaneCollection collection && result.hit)
            collection.Planes.Add(new B2CollisionPlane(result.plane, float.MaxValue, 0, true));
        return true;
    }

    private static void ValidateBox(Box box)
    {
        if (!float.IsFinite(box.X) || !float.IsFinite(box.Y) || !float.IsFinite(box.Width) ||
            !float.IsFinite(box.Height) || box.Width <= 0 || box.Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(box), "Collision rectangles must be finite and have positive dimensions.");
    }

    private void VerifyUsable()
    {
        VerifyOwnerThread(); ObjectDisposedException.ThrowIf(_disposed, this);
    }
    private void VerifyOwnerThread()
    {
        if (Environment.CurrentManagedThreadId != _ownerThread)
            throw new InvalidOperationException("Box2DPlayerMotion must only be used on its creating thread.");
    }
    private sealed class PlaneCollection(List<B2CollisionPlane> planes)
    {
        public List<B2CollisionPlane> Planes { get; } = planes;
    }
}
