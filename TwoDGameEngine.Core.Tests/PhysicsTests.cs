using System.Numerics;
using TwoDGameEngine.Core;

namespace _TwoDGameEngine.Core.Tests;

public sealed class PhysicsTests
{
    [Fact]
    public void FixedStepGravityIsIndependentOfFrameRate()
    {
        var sixtyFps = CreateFallingBody();
        var thirtyFps = CreateFallingBody();

        for (var i = 0; i < 60; i++)
            sixtyFps.Simulation.Update(1f / 60f);
        for (var i = 0; i < 30; i++)
            thirtyFps.Simulation.Update(1f / 30f);

        var sixtyFpsPosition = sixtyFps.Simulation.Registry.GetComponent<TransformComponent>(sixtyFps.Entity).Position;
        var thirtyFpsPosition = thirtyFps.Simulation.Registry.GetComponent<TransformComponent>(thirtyFps.Entity).Position;
        Assert.True(MathF.Abs(sixtyFpsPosition.Y - thirtyFpsPosition.Y) < 2,
            $"60 FPS Y={sixtyFpsPosition.Y}, 30 FPS Y={thirtyFpsPosition.Y}");
    }

    [Fact]
    public void OverlappingCirclesSeparate()
    {
        var registry = new Registry();
        var a = registry.CreateEntity();
        var b = registry.CreateEntity();
        registry.AddComponent(a, new TransformComponent { Position = new Vector2(0, 0), Scale = Vector2.One });
        registry.AddComponent(b, new TransformComponent { Position = new Vector2(50, 0), Scale = Vector2.One });
        registry.AddComponent(a, new PhysicsBodyComponent { BodyType = PhysicsBodyType.Dynamic, Mass = 1 });
        registry.AddComponent(b, new PhysicsBodyComponent { BodyType = PhysicsBodyType.Dynamic, Mass = 1 });
        registry.AddComponent(a, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Circle, Radius = 30 });
        registry.AddComponent(b, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Circle, Radius = 30 });

        var simulation = new Simulation(registry);
        for (var i = 0; i < 10; i++)
            simulation.Update(1f / 60f);

        var aPosition = registry.GetComponent<TransformComponent>(a).Position;
        var bPosition = registry.GetComponent<TransformComponent>(b).Position;
        var centerDistance = (bPosition.X + 30 - (aPosition.X + 30));
        Assert.True(centerDistance >= 59.5f, $"Circle center distance was {centerDistance}");
    }

    [Fact]
    public void OverlappingBoxesSeparate()
    {
        var registry = new Registry();
        var a = registry.CreateEntity();
        var b = registry.CreateEntity();
        registry.AddComponent(a, new TransformComponent { Position = new Vector2(0, 0), Scale = Vector2.One });
        registry.AddComponent(b, new TransformComponent { Position = new Vector2(40, 0), Scale = Vector2.One });
        registry.AddComponent(a, new PhysicsBodyComponent { BodyType = PhysicsBodyType.Dynamic, Mass = 1 });
        registry.AddComponent(b, new PhysicsBodyComponent { BodyType = PhysicsBodyType.Dynamic, Mass = 1 });
        registry.AddComponent(a, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Box, Width = 50, Height = 50 });
        registry.AddComponent(b, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Box, Width = 50, Height = 50 });

        var simulation = new Simulation(registry);
        for (var i = 0; i < 10; i++)
            simulation.Update(1f / 60f);

        var aPosition = registry.GetComponent<TransformComponent>(a).Position;
        var bPosition = registry.GetComponent<TransformComponent>(b).Position;
        Assert.True(bPosition.X >= aPosition.X + 50 ||
                    bPosition.X + 50 <= aPosition.X,
            $"Boxes overlapped: A={aPosition.X}, B={bPosition.X}");
    }

    [Fact]
    public void AccumulatedForceAndTorqueAreIntegrated()
    {
        var registry = new Registry();
        var entity = registry.CreateEntity();
        registry.AddComponent(entity, new TransformComponent { Position = Vector2.Zero, Scale = Vector2.One });
        var body = new PhysicsBodyComponent
        {
            BodyType = PhysicsBodyType.Dynamic,
            Mass = 2,
            GravityScale = 0
        };
        body.AddForce(new Vector2(20, 0));
        body.AddTorque(100);
        registry.AddComponent(entity, body);
        registry.AddComponent(entity, new PhysicsShapeComponent
        {
            ShapeType = PhysicsShapeType.Box,
            Width = 10,
            Height = 10
        });

        var simulation = new Simulation(registry);
        simulation.Update(1f / 60f);

        body = registry.GetComponent<PhysicsBodyComponent>(entity);
        Assert.InRange(body.Velocity.X, 0.16f, 0.17f);
        Assert.True(body.AngularVelocity > 0);
        Assert.Equal(Vector2.Zero, body.AccumulatedForce);
        Assert.Equal(0, body.AccumulatedTorque);
    }

    [Fact]
    public void ImpulseAtPointProducesLinearAndAngularVelocity()
    {
        var registry = new Registry();
        var entity = registry.CreateEntity();
        registry.AddComponent(entity, new TransformComponent { Position = Vector2.Zero, Scale = Vector2.One });
        var body = new PhysicsBodyComponent
        {
            BodyType = PhysicsBodyType.Dynamic,
            Mass = 2,
            GravityScale = 0
        };
        registry.AddComponent(entity, body);
        registry.AddComponent(entity, new PhysicsShapeComponent
        {
            ShapeType = PhysicsShapeType.Circle,
            Radius = 10
        });

        var simulation = new Simulation(registry);
        simulation.Update(1f / 60f);
        body = registry.GetComponent<PhysicsBodyComponent>(entity);
        body.ApplyImpulseAtPoint(new Vector2(0, 20), new Vector2(10, 0));
        registry.AddComponent(entity, body);

        Assert.Equal(10, body.Velocity.Y);
        Assert.True(body.AngularVelocity > 0);
    }

    [Fact]
    public void CollisionAppliesFrictionAndAngularResponse()
    {
        var registry = new Registry();
        var a = registry.CreateEntity();
        var b = registry.CreateEntity();
        registry.AddComponent(a, new TransformComponent { Position = new Vector2(0, 0), Scale = Vector2.One });
        registry.AddComponent(b, new TransformComponent { Position = new Vector2(50, 0), Scale = Vector2.One });
        registry.AddComponent(a, new PhysicsBodyComponent
        {
            BodyType = PhysicsBodyType.Dynamic,
            Mass = 1,
            GravityScale = 0,
            Velocity = new Vector2(50, 100)
        });
        registry.AddComponent(b, new PhysicsBodyComponent
        {
            BodyType = PhysicsBodyType.Dynamic,
            Mass = 1,
            GravityScale = 0
        });
        registry.AddComponent(a, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Circle, Radius = 30 });
        registry.AddComponent(b, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Circle, Radius = 30 });
        registry.AddComponent(a, new PhysicsMaterialComponent { Friction = 0.8f, Restitution = 0 });
        registry.AddComponent(b, new PhysicsMaterialComponent { Friction = 0.8f, Restitution = 0 });

        var simulation = new Simulation(registry) { PhysicsGravityY = 0 };
        simulation.Update(1f / 60f);

        var aBody = registry.GetComponent<PhysicsBodyComponent>(a);
        Assert.True(aBody.AngularVelocity != 0);
        Assert.True(MathF.Abs(aBody.Velocity.Y) < 100);
    }

    [Fact]
    public void OverlappingPolygonsSeparate()
    {
        var registry = new Registry();
        var a = registry.CreateEntity();
        var b = registry.CreateEntity();
        var triangle = new[] { new Vector2(0, -30), new Vector2(30, 30), new Vector2(-30, 30) };
        registry.AddComponent(a, new TransformComponent { Position = new Vector2(0, 0), Scale = Vector2.One });
        registry.AddComponent(b, new TransformComponent { Position = new Vector2(20, 0), Scale = Vector2.One });
        registry.AddComponent(a, new PhysicsBodyComponent { BodyType = PhysicsBodyType.Dynamic, Mass = 1, GravityScale = 0 });
        registry.AddComponent(b, new PhysicsBodyComponent { BodyType = PhysicsBodyType.Dynamic, Mass = 1, GravityScale = 0 });
        registry.AddComponent(a, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Polygon, Vertices = triangle });
        registry.AddComponent(b, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Polygon, Vertices = triangle });

        var simulation = new Simulation(registry) { PhysicsGravityY = 0 };
        for (var i = 0; i < 10; i++)
            simulation.Update(1f / 60f);

        var aPosition = registry.GetComponent<TransformComponent>(a).Position;
        var bPosition = registry.GetComponent<TransformComponent>(b).Position;
        Assert.True(MathF.Abs(bPosition.X - aPosition.X) > 20);
    }

    [Fact]
    public void IterativeSolverKeepsStackAboveStaticFloor()
    {
        var registry = new Registry();
        var floor = registry.CreateEntity();
        var box = registry.CreateEntity();

        registry.AddComponent(floor, new TransformComponent { Position = new Vector2(0, 100), Scale = Vector2.One });
        registry.AddComponent(floor, new PhysicsBodyComponent { BodyType = PhysicsBodyType.Static, Mass = 0 });
        registry.AddComponent(floor, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Box, Width = 200, Height = 20 });

        registry.AddComponent(box, new TransformComponent { Position = new Vector2(75, 60), Scale = Vector2.One });
        registry.AddComponent(box, new PhysicsBodyComponent
        {
            BodyType = PhysicsBodyType.Dynamic,
            Mass = 1,
            GravityScale = 1
        });
        registry.AddComponent(box, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Box, Width = 50, Height = 50 });
        registry.AddComponent(box, new PhysicsMaterialComponent { Friction = 0.8f, Restitution = 0 });

        var simulation = new Simulation(registry)
        {
            PhysicsGravityY = 980,
            PhysicsSolverIterations = 8
        };
        for (var i = 0; i < 120; i++)
            simulation.Update(1f / 60f);

        var boxPosition = registry.GetComponent<TransformComponent>(box).Position;
        Assert.InRange(boxPosition.Y + 50, 95, 105);
    }

    [Fact]
    public void PhysicsIntegrationsClampRunawayVelocity()
    {
        var registry = new Registry();
        var entity = registry.CreateEntity();
        registry.AddComponent(entity, new TransformComponent { Position = new Vector2(100, 100), Scale = Vector2.One });
        registry.AddComponent(entity, new PhysicsBodyComponent
        {
            BodyType = PhysicsBodyType.Dynamic,
            Mass = 1,
            GravityScale = 0,
            Velocity = new Vector2(5000, 0)
        });
        registry.AddComponent(entity, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Circle, Radius = 10 });

        var simulation = new Simulation(registry)
        {
            PhysicsGravityY = 0,
            PhysicsMaxLinearSpeed = 1800
        };
        simulation.Update(1f / 60f);

        var body = registry.GetComponent<PhysicsBodyComponent>(entity);
        Assert.InRange(body.Velocity.Length(), 1799, 1800);
    }

    private static (Simulation Simulation, EntityHandle Entity) CreateFallingBody()
    {
        var registry = new Registry();
        var entity = registry.CreateEntity();
        registry.AddComponent(entity, new TransformComponent { Position = new Vector2(0, 100), Scale = Vector2.One });
        registry.AddComponent(entity, new PhysicsBodyComponent
        {
            BodyType = PhysicsBodyType.Dynamic,
            Mass = 1,
            GravityScale = 1
        });
        registry.AddComponent(entity, new PhysicsShapeComponent { ShapeType = PhysicsShapeType.Circle, Radius = 10 });
        var simulation = new Simulation(registry) { PhysicsGravityY = 980 };
        return (simulation, entity);
    }
}
