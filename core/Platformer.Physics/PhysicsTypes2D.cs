using System.Numerics;

namespace Platformer.Physics;

public enum PhysicsBodyType2D { Static, Kinematic, Dynamic }
public enum ColliderShape2D { Box, Circle, Capsule }

/// <summary>Opaque ID for a body in one PhysicsWorld2D instance.</summary>
public readonly record struct BodyId2D(int Value);

/// <summary>All distances are pixels, angles are degrees, and +Y points down.</summary>
public sealed record PhysicsWorldSettings2D
{
    public float PixelsPerMeter { get; init; } = 64;
    public Vector2 GravityPixelsPerSecondSquared { get; init; } = new(0, 1200);
    public int Substeps { get; init; } = 4;
}

/// <summary>Position is the collider center in world pixels.</summary>
public sealed record BodyDefinition2D
{
    public PhysicsBodyType2D Type { get; init; } = PhysicsBodyType2D.Static;
    public ColliderShape2D Shape { get; init; } = ColliderShape2D.Box;
    public Vector2 Position { get; init; }
    public Vector2 Size { get; init; } = new(32, 32);
    public float Radius { get; init; } = 16;
    public float Density { get; init; } = 1;
    public float Friction { get; init; } = 0.3f;
    public float Restitution { get; init; }
    public float GravityScale { get; init; } = 1;
    public bool FixedRotation { get; init; }
    public bool IsSensor { get; init; }
    public ulong CollisionCategoryBits { get; init; } = 1;
    public ulong CollisionMaskBits { get; init; } = ulong.MaxValue;
    public int CollisionGroupIndex { get; init; }
    public bool Enabled { get; init; } = true;
}

public readonly record struct BodyState2D(
    BodyId2D Id, PhysicsBodyType2D Type, Vector2 Position, float RotationDegrees,
    Vector2 Velocity, float AngularVelocityDegreesPerSecond, float MassKilograms, bool Enabled);
