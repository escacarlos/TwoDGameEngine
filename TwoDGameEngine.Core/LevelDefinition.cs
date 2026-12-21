using System.Numerics;

namespace TwoDGameEngine.Core;

public sealed record LevelAssetDefinition(string Type, string Id, string File, int? FontSize = null);

public sealed record LevelPhysicsDefinition(float GravityY = 0);

public sealed record LevelSpriteDefinition(
    string TextureAssetId,
    int Width,
    int Height,
    int ZIndex = 0,
    bool Fixed = false,
    int SourceX = 0,
    int SourceY = 0);

public sealed record LevelPhysicsBodyDefinition(
    PhysicsBodyType Type,
    float Mass = 1,
    float LinearDamping = 0,
    float AngularDamping = 0,
    float GravityScale = 1,
    Vector2? Velocity = null,
    float AngularVelocity = 0);

public sealed record LevelPhysicsShapeDefinition(
    PhysicsShapeType Type,
    float Width = 0,
    float Height = 0,
    float Radius = 0,
    IReadOnlyList<Vector2>? Vertices = null);

public sealed record LevelPhysicsMaterialDefinition(float Friction = 0.5f, float Restitution = 0.2f);

public sealed record LevelRigidBodyDefinition(Vector2 Velocity);
public sealed record LevelAnimationDefinition(int NumFrames = 1, float SpeedRate = 1);
public sealed record LevelBoxColliderDefinition(int Width, int Height, Vector2? Offset = null);
public sealed record LevelHealthDefinition(int HealthPercentage = 100);
public sealed record LevelProjectileEmitterDefinition(
    Vector2 ProjectileVelocity,
    float RepeatFrequency = 0,
    float ProjectileDuration = 10,
    int HitPercentDamage = 10,
    bool Friendly = false);
public sealed record LevelKeyboardControllerDefinition(
    Vector2 UpVelocity,
    Vector2 RightVelocity,
    Vector2 DownVelocity,
    Vector2 LeftVelocity);

public sealed record LevelTilemapDefinition(
    string TextureAssetId,
    int TileSize,
    float Scale,
    string MapPath);

public sealed record LevelEntityDefinition(
    Vector2 Position,
    Vector2? Scale = null,
    float Rotation = 0,
    string? Tag = null,
    string? Group = null,
    LevelSpriteDefinition? Sprite = null,
    LevelPhysicsBodyDefinition? PhysicsBody = null,
    LevelPhysicsShapeDefinition? PhysicsShape = null,
    LevelPhysicsMaterialDefinition? PhysicsMaterial = null,
    LevelRigidBodyDefinition? RigidBody = null,
    LevelAnimationDefinition? Animation = null,
    LevelBoxColliderDefinition? BoxCollider = null,
    LevelHealthDefinition? Health = null,
    LevelProjectileEmitterDefinition? ProjectileEmitter = null,
    LevelKeyboardControllerDefinition? KeyboardController = null,
    bool CameraFollow = false);

public sealed record LevelDefinition(
    string Name,
    int MapWidth,
    int MapHeight,
    IReadOnlyList<LevelAssetDefinition> Assets,
    IReadOnlyList<LevelEntityDefinition> Entities,
    LevelPhysicsDefinition? Physics = null,
    LevelTilemapDefinition? Tilemap = null);

public sealed class LevelFactory
{
    public LoadedLevel Load(Registry registry, LevelDefinition level)
    {
        foreach (var asset in level.Assets)
        {
            // Assets are consumed by the MonoGame host; this pass is intentionally only ECS materialization.
        }

        if (level.Tilemap is not null)
        {
            var tilemap = level.Tilemap;
            var mapPath = ResolveMapPath(tilemap.MapPath);
            var rows = File.ReadAllLines(mapPath)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => line.Split(',', StringSplitOptions.TrimEntries)
                    .Where(index => index.Length > 0)
                    .ToArray())
                .ToArray();

            for (var y = 0; y < rows.Length; y++)
            {
                for (var x = 0; x < rows[y].Length; x++)
                {
                    var index = rows[y][x];
                    if (index.Length != 2 || !char.IsDigit(index[0]) || !char.IsDigit(index[1]))
                        throw new InvalidDataException($"Invalid two-digit tile index '{index}'.");

                    var entity = registry.CreateEntity();
                    registry.AddComponent(entity, new TransformComponent
                    {
                        Position = new Vector2(x * tilemap.TileSize * tilemap.Scale, y * tilemap.TileSize * tilemap.Scale),
                        Scale = new Vector2(tilemap.Scale, tilemap.Scale)
                    });
                    registry.AddComponent(entity, new SpriteComponent
                    {
                        AssetId = tilemap.TextureAssetId,
                        Width = tilemap.TileSize,
                        Height = tilemap.TileSize,
                        ZIndex = 0,
                        SourceX = (index[1] - '0') * tilemap.TileSize,
                        SourceY = (index[0] - '0') * tilemap.TileSize
                    });
                }
            }
        }

        foreach (var entityDefinition in level.Entities)
        {
            var entity = registry.CreateEntity();
            if (entityDefinition.Tag is not null)
                registry.Tag(entity, entityDefinition.Tag);
            if (entityDefinition.Group is not null)
                registry.Group(entity, entityDefinition.Group);

            registry.AddComponent(entity, new TransformComponent
            {
                Position = entityDefinition.Position,
                Scale = entityDefinition.Scale ?? Vector2.One,
                Rotation = entityDefinition.Rotation
            });

            if (entityDefinition.Sprite is not null)
            {
                var sprite = entityDefinition.Sprite;
                registry.AddComponent(entity, new SpriteComponent
                {
                    AssetId = sprite.TextureAssetId,
                    Width = sprite.Width,
                    Height = sprite.Height,
                    ZIndex = sprite.ZIndex,
                    Fixed = sprite.Fixed,
                    SourceX = sprite.SourceX,
                    SourceY = sprite.SourceY
                });
            }

            if (entityDefinition.PhysicsBody is not null)
            {
                var body = entityDefinition.PhysicsBody;
                registry.AddComponent(entity, new PhysicsBodyComponent
                {
                    BodyType = body.Type,
                    Mass = body.Mass,
                    LinearDamping = body.LinearDamping,
                    AngularDamping = body.AngularDamping,
                    GravityScale = body.GravityScale,
                    Velocity = body.Velocity ?? Vector2.Zero,
                    AngularVelocity = body.AngularVelocity
                });
            }

            if (entityDefinition.PhysicsShape is not null)
            {
                var shape = entityDefinition.PhysicsShape;
                registry.AddComponent(entity, new PhysicsShapeComponent
                {
                    ShapeType = shape.Type,
                    Width = shape.Width,
                    Height = shape.Height,
                    Radius = shape.Radius,
                    Vertices = shape.Vertices?.ToArray()
                });
            }

            if (entityDefinition.PhysicsMaterial is not null)
            {
                var material = entityDefinition.PhysicsMaterial;
                registry.AddComponent(entity, new PhysicsMaterialComponent
                {
                    Friction = material.Friction,
                    Restitution = material.Restitution
                });
            }
            if (entityDefinition.RigidBody is not null)
                registry.AddComponent(entity, new RigidBodyComponent { Velocity = entityDefinition.RigidBody.Velocity });
            if (entityDefinition.Animation is not null)
                registry.AddComponent(entity, new AnimationComponent
                {
                    NumFrames = entityDefinition.Animation.NumFrames,
                    SpeedRate = entityDefinition.Animation.SpeedRate
                });
            if (entityDefinition.BoxCollider is not null)
                registry.AddComponent(entity, new BoxColliderComponent
                {
                    Width = entityDefinition.BoxCollider.Width,
                    Height = entityDefinition.BoxCollider.Height,
                    Offset = entityDefinition.BoxCollider.Offset ?? Vector2.Zero
                });
            if (entityDefinition.Health is not null)
                registry.AddComponent(entity, new HealthComponent { HealthPercentage = entityDefinition.Health.HealthPercentage });
            if (entityDefinition.ProjectileEmitter is not null)
            {
                var emitter = entityDefinition.ProjectileEmitter;
                registry.AddComponent(entity, new ProjectileEmitterComponent
                {
                    ProjectileVelocity = emitter.ProjectileVelocity,
                    RepeatFrequency = emitter.RepeatFrequency,
                    ProjectileDuration = emitter.ProjectileDuration,
                    HitPercentDamage = emitter.HitPercentDamage,
                    IsFriendly = emitter.Friendly
                });
            }
            if (entityDefinition.KeyboardController is not null)
            {
                var controller = entityDefinition.KeyboardController;
                registry.AddComponent(entity, new KeyboardControlledComponent
                {
                    UpVelocity = controller.UpVelocity,
                    RightVelocity = controller.RightVelocity,
                    DownVelocity = controller.DownVelocity,
                    LeftVelocity = controller.LeftVelocity
                });
                registry.AddComponent(entity, new FacingComponent { Direction = -Vector2.UnitY });
            }
            if (entityDefinition.CameraFollow)
                registry.AddComponent(entity, new CameraFollowComponent());
        }

        var assets = level.Assets
            .Select(asset => new LevelAsset(asset.Type, asset.Id, asset.File, asset.FontSize))
            .ToArray();
        return new LoadedLevel(level.Name, assets, level.MapWidth, level.MapHeight, level.Physics?.GravityY ?? 0);
    }

    private static string ResolveMapPath(string mapPath)
    {
        var normalized = mapPath.Replace("./", "")
            .Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);
        var candidates = new[]
        {
            mapPath,
            normalized,
            Path.Combine(AppContext.BaseDirectory, normalized),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", normalized))
        };
        return candidates.FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException($"Tilemap file '{mapPath}' was not found.", mapPath);
    }
}
