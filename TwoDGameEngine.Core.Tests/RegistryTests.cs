using System.Numerics;
using TwoDGameEngine.Core;

namespace TwoDGameEngine.Core.Tests;

public sealed class RegistryTests
{
    [Fact]
    public void ComponentsAndQueriesUseTheRegistry()
    {
        var registry = new Registry();
        var entity = registry.CreateEntity();
        registry.AddComponent(entity, new TransformComponent { Position = new Vector2(10, 20) });
        registry.AddComponent(entity, new RigidBodyComponent { Velocity = new Vector2(1, 0) });

        Assert.True(registry.HasComponent<TransformComponent>(entity));
        Assert.Equal(new Vector2(10, 20), registry.GetComponent<TransformComponent>(entity).Position);
        Assert.Single(registry.Query<TransformComponent, RigidBodyComponent>());
    }

    [Fact]
    public void KilledEntitiesAreRemovedAndTheirIdsAreReused()
    {
        var registry = new Registry();
        var first = registry.CreateEntity();
        var second = registry.CreateEntity();

        registry.KillEntity(first);
        registry.Update();

        Assert.False(registry.IsAlive(first));
        Assert.True(registry.IsAlive(second));
        Assert.NotEqual(first, registry.CreateEntity());
    }

    [Fact]
    public void TagsAndGroupsSurviveUntilEntityRemoval()
    {
        var registry = new Registry();
        var entity = registry.CreateEntity();
        registry.Tag(entity, "player");
        registry.Group(entity, "enemies");

        Assert.True(registry.HasTag(entity, "player"));
        Assert.True(registry.BelongsToGroup(entity, "enemies"));
    }

    [Fact]
    public void LevelOneLoadsItsAssetsTilemapAndEntities()
    {
        var repositoryRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var levelPath = Path.Combine(repositoryRoot, "assets", "levels", "level1.json");
        var registry = new Registry();

        var level = new LevelLoader().Load(registry, levelPath);

        Assert.NotEmpty(level.Assets);
        Assert.True(level.MapWidth > 0);
        Assert.True(level.MapHeight > 0);
        Assert.NotEmpty(registry.Entities);
    }

    [Fact]
    public void FriendlyProjectileDestroyingEnemyIncreasesScore()
    {
        var registry = new Registry();
        var simulation = new Simulation(registry);
        var projectile = registry.CreateEntity();
        var enemy = registry.CreateEntity();
        registry.Group(projectile, "projectiles");
        registry.Group(enemy, "enemies");
        registry.AddComponent(projectile, new TransformComponent { Position = new Vector2(10, 10), Scale = Vector2.One });
        registry.AddComponent(enemy, new TransformComponent { Position = new Vector2(10, 10), Scale = Vector2.One });
        registry.AddComponent(projectile, new BoxColliderComponent { Width = 4, Height = 4 });
        registry.AddComponent(enemy, new BoxColliderComponent { Width = 32, Height = 32 });
        registry.AddComponent(projectile, new ProjectileComponent
        {
            IsFriendly = true,
            HitPercentDamage = 100,
            Duration = 10,
            StartTime = 0
        });
        registry.AddComponent(enemy, new HealthComponent { HealthPercentage = 100 });

        simulation.Update(0.016f);

        Assert.Equal(1, simulation.Score);
    }
}
