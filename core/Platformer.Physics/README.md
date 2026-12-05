# Platformer.Physics

UI-neutral 2D physics library used by the IT008 WinForms coursework. The UI can remain a WinForms project; this library references only `Platformer.Core` and the pinned `Box2D.NET` package.

## Dependency and reuse record

- Upstream: [Box2D.NET](https://github.com/ikpil/Box2D.NET)
- NuGet: `Box2D.NET` **3.1.654**, exact version pinned in the project and lock file.
- Upstream repository commit recorded by that package: `5efc96def866edbb4e5a9368d84de5bf8c2dcaca`.
- License: MIT; included at [licenses/Box2D.NET.LICENSE.txt](licenses/Box2D.NET.LICENSE.txt).
- Reuse scope: rigid body world, collision detection and resolution, box/circle/capsule shapes, forces, impulses, overlap query, and the upstream character mover/plane-solver APIs.
- Original adapter code: pixels/+Y-down conversions, body IDs, ownership validation, API validation, body definitions, and the `IPlayerMotion` bridge. It does not fork or reimplement Box2D's rigid-body solver.

## Coordinate and lifetime rules

`PhysicsWorld2D` uses pixels, seconds, degrees, and a positive-down Y axis. A body's `Position` is its collider center. `Box` used by the Core game is top-left based. `PixelsPerMeter` defaults to 64. Native objects belong to the creating thread and are destroyed by `Dispose`; do not call them from `Paint`, a background thread, or after disposal. GPU rendering is a separate library and physics does not require a graphics device.

## General rigid-body use

Create a `PhysicsWorld2D` once per simulation session, add static level bodies and dynamic entities, then step it from a fixed-rate game loop. Use the returned `BodyId2D` to control/query bodies. Static, kinematic and dynamic types, box/circle/capsule collision geometry, density, friction, restitution, gravity scale, rotation lock, sensors, category/mask/group filtering, enable/disable, forces, impulses, transforms, linear/angular velocities, mass reporting and AABB overlap queries are exposed.

```csharp
using var physics = new PhysicsWorld2D(new PhysicsWorldSettings2D
{
    PixelsPerMeter = 64,
    GravityPixelsPerSecondSquared = new Vector2(0, 1200)
});

physics.CreateBody(new BodyDefinition2D
{
    Position = new Vector2(480, 520), // static floor center
    Size = new Vector2(960, 40)
});
BodyId2D player = physics.CreateBody(new BodyDefinition2D
{
    Type = PhysicsBodyType2D.Dynamic,
    Shape = ColliderShape2D.Capsule,
    Position = new Vector2(100, 100),
    Size = new Vector2(30, 54),
    Density = 1,
    Friction = 0.4f,
    Restitution = 0
});

physics.Step(1f / 60); // call one fixed step, typically from the WinForms Timer loop
BodyState2D state = physics.GetBodyState(player);
```

For the sample platformer, use the specialized swept capsule movement provider. `Platformer.Core.Game` retains jump/input, coins, hazards, checkpoints, and win/loss rules while the adapter resolves player motion against its frozen platform list:

```csharp
using var game = new Game(DemoLevels.FirstSteps(),
    solids => new Box2DPlayerMotion(solids));
game.Advance(Game.StepSeconds, left: false, right: true, jumpPressed: false);
Box playerRectangle = game.Player;
```

The platformer provider creates static Box2D shapes for the supplied level, adds invisible left/right/top boundaries matching the Core world's original clamps, and leaves the bottom open for fall/respawn rules. The player's 30×54 pixel rectangle is approximated by Box2D.NET's swept capsule mover; jump gravity and horizontal acceleration remain owned by Core. The general dynamic rigid-body API is separate from this character controller.
