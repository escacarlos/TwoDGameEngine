using System.Numerics;
using System.Text.Json;

namespace TwoDGameEngine.Core;

public sealed record LevelAsset(string Type, string Id, string File, int? FontSize);
public sealed record LoadedLevel(string Name, IReadOnlyList<LevelAsset> Assets, int MapWidth, int MapHeight, float PhysicsGravityY);

public sealed class LevelLoader
{
    public LoadedLevel Load(Registry registry, string levelPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(levelPath));
        var root = document.RootElement;
        var name = root.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? "" : "";
        var assets = new List<LevelAsset>();
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            var type = asset.GetProperty("type").GetString()!;
            var id = asset.GetProperty("id").GetString()!;
            var file = asset.GetProperty("file").GetString()!;
            var fontSize = asset.TryGetProperty("font_size", out var font) ? font.GetInt32() : (int?)null;
            assets.Add(new LevelAsset(type, id, file, fontSize));
        }

        var columns = 0;
        var rowsCount = 0;
        var tileSize = 0;
        var scale = 1.0;
        if (root.TryGetProperty("tilemap", out var tilemap))
        {
            tileSize = tilemap.GetProperty("tile_size").GetInt32();
            scale = tilemap.TryGetProperty("scale", out var scaleElement) ? scaleElement.GetDouble() : 1.0;
            var textureAssetId = tilemap.GetProperty("texture_asset_id").GetString()!;
            var rows = tilemap.GetProperty("tiles").EnumerateArray().Select(row =>
                row.EnumerateArray().Select(tile => tile.GetString()!).ToArray()).ToArray();
            columns = rows.Length == 0 ? 0 : rows[0].Length;
            rowsCount = rows.Length;
            for (var y = 0; y < rows.Length; y++)
            {
                if (rows[y].Length != columns)
                    throw new InvalidDataException("Tilemap rows must have the same number of tiles.");
                for (var x = 0; x < columns; x++)
                {
                    var index = rows[y][x];
                    if (index.Length != 2 || !char.IsDigit(index[0]) || !char.IsDigit(index[1]))
                        throw new InvalidDataException($"Invalid two-digit tile index '{index}'.");
                    var entity = registry.CreateEntity();
                    registry.AddComponent(entity, new TransformComponent
                    {
                        Position = new Vector2((float)(x * scale * tileSize), (float)(y * scale * tileSize)),
                        Scale = new Vector2((float)scale, (float)scale)
                    });
                    registry.AddComponent(entity, new SpriteComponent
                    {
                        AssetId = textureAssetId,
                        Width = tileSize,
                        Height = tileSize,
                        SourceX = (index[1] - '0') * tileSize,
                        SourceY = (index[0] - '0') * tileSize
                    });
                }
            }
        }

        foreach (var entityData in root.GetProperty("entities").EnumerateArray())
        {
            var entity = registry.CreateEntity();
            if (entityData.TryGetProperty("tag", out var tag))
                registry.Tag(entity, tag.GetString()!);
            if (entityData.TryGetProperty("group", out var group))
                registry.Group(entity, group.GetString()!);
            if (entityData.TryGetProperty("components", out var components))
                AddComponents(registry, entity, components);
        }

        var physicsGravityY = root.TryGetProperty("physics", out var physics) &&
                              physics.TryGetProperty("gravity_y", out var gravity)
            ? (float)gravity.GetDouble()
            : 0;
        var mapWidth = root.TryGetProperty("map_width", out var exportedWidth)
            ? exportedWidth.GetInt32()
            : (int)(columns * tileSize * scale);
        var mapHeight = root.TryGetProperty("map_height", out var exportedHeight)
            ? exportedHeight.GetInt32()
            : (int)(rowsCount * tileSize * scale);
        return new LoadedLevel(name, assets, mapWidth, mapHeight, physicsGravityY);
    }

    private static void AddComponents(Registry registry, EntityHandle entity, JsonElement components)
    {
        if (components.TryGetProperty("transform", out var t))
            registry.AddComponent(entity, new TransformComponent
            {
                Position = ReadVector(t.GetProperty("position"), Vector2.Zero),
                Scale = ReadVector(t.GetProperty("scale"), Vector2.One),
                Rotation = t.TryGetProperty("rotation", out var rotation) ? (float)rotation.GetDouble() : 0
            });
        if (components.TryGetProperty("rigidbody", out var r))
            registry.AddComponent(entity, new RigidBodyComponent { Velocity = ReadVector(r.GetProperty("velocity"), Vector2.Zero) });
        if (components.TryGetProperty("physics_body", out var pb))
        {
            var bodyType = pb.TryGetProperty("type", out var type)
                ? Enum.Parse<PhysicsBodyType>(type.GetString()!, true)
                : PhysicsBodyType.Dynamic;
            registry.AddComponent(entity, new PhysicsBodyComponent
            {
                BodyType = bodyType,
                Mass = pb.TryGetProperty("mass", out var mass) ? (float)mass.GetDouble() : (bodyType == PhysicsBodyType.Dynamic ? 1 : 0),
                LinearDamping = pb.TryGetProperty("linear_damping", out var linearDamping) ? (float)linearDamping.GetDouble() : 0,
                AngularDamping = pb.TryGetProperty("angular_damping", out var angularDamping) ? (float)angularDamping.GetDouble() : 0,
                GravityScale = pb.TryGetProperty("gravity_scale", out var gravityScale) ? (float)gravityScale.GetDouble() : 1,
                Velocity = pb.TryGetProperty("velocity", out var velocity) ? ReadVector(velocity, Vector2.Zero) : Vector2.Zero,
                AngularVelocity = pb.TryGetProperty("angular_velocity", out var angularVelocity) ? (float)angularVelocity.GetDouble() : 0
            });
        }
        if (components.TryGetProperty("physics_shape", out var ps))
        {
            var shapeType = Enum.Parse<PhysicsShapeType>(ps.GetProperty("type").GetString()!, true);
            registry.AddComponent(entity, new PhysicsShapeComponent
            {
                ShapeType = shapeType,
                Width = ps.TryGetProperty("width", out var width) ? (float)width.GetDouble() : 0,
                Height = ps.TryGetProperty("height", out var height) ? (float)height.GetDouble() : 0,
                Radius = ps.TryGetProperty("radius", out var radius) ? (float)radius.GetDouble() : 0,
                Vertices = ps.TryGetProperty("vertices", out var vertices)
                    ? vertices.EnumerateArray().Select(v => ReadVector(v, Vector2.Zero)).ToArray()
                    : null
            });
        }
        if (components.TryGetProperty("physics_material", out var pm))
            registry.AddComponent(entity, new PhysicsMaterialComponent
            {
                Friction = pm.TryGetProperty("friction", out var friction) ? (float)friction.GetDouble() : 0.5f,
                Restitution = pm.TryGetProperty("restitution", out var restitution) ? (float)restitution.GetDouble() : 0.2f
            });
        if (components.TryGetProperty("sprite", out var s))
            registry.AddComponent(entity, new SpriteComponent
            {
                AssetId = s.GetProperty("texture_asset_id").GetString()!,
                Width = s.GetProperty("width").GetInt32(),
                Height = s.GetProperty("height").GetInt32(),
                ZIndex = s.TryGetProperty("z_index", out var z) ? z.GetInt32() : 0,
                Fixed = s.TryGetProperty("fixed", out var fixedValue) && fixedValue.GetBoolean(),
                SourceX = s.TryGetProperty("src_rect_x", out var sx) ? sx.GetInt32() : 0,
                SourceY = s.TryGetProperty("src_rect_y", out var sy) ? sy.GetInt32() : 0
            });
        if (components.TryGetProperty("animation", out var a))
            registry.AddComponent(entity, new AnimationComponent
            {
                NumFrames = a.TryGetProperty("num_frames", out var n) ? n.GetInt32() : 1,
                SpeedRate = a.TryGetProperty("speed_rate", out var speed) ? (float)speed.GetDouble() : 1
            });
        if (components.TryGetProperty("boxcollider", out var c))
            registry.AddComponent(entity, new BoxColliderComponent
            {
                Width = c.GetProperty("width").GetInt32(),
                Height = c.GetProperty("height").GetInt32(),
                Offset = c.TryGetProperty("offset", out var offset) ? ReadVector(offset, Vector2.Zero) : Vector2.Zero
            });
        if (components.TryGetProperty("health", out var h))
            registry.AddComponent(entity, new HealthComponent
            {
                HealthPercentage = h.TryGetProperty("health_percentage", out var hp) ? hp.GetInt32() : 100
            });
        if (components.TryGetProperty("projectile_emitter", out var e))
            registry.AddComponent(entity, new ProjectileEmitterComponent
            {
                ProjectileVelocity = ReadVector(e.GetProperty("projectile_velocity"), Vector2.Zero),
                RepeatFrequency = e.TryGetProperty("repeat_frequency", out var frequency) ? (float)frequency.GetDouble() : 0,
                ProjectileDuration = e.TryGetProperty("projectile_duration", out var duration) ? (float)duration.GetDouble() : 10,
                HitPercentDamage = e.TryGetProperty("hit_percentage_damage", out var damage) ? damage.GetInt32() : 10,
                IsFriendly = e.TryGetProperty("friendly", out var friendly) && friendly.GetBoolean()
            });
        if (components.TryGetProperty("camera_follow", out _))
            registry.AddComponent(entity, new CameraFollowComponent());
        if (components.TryGetProperty("keyboard_controller", out var k))
        {
            registry.AddComponent(entity, new KeyboardControlledComponent
            {
                UpVelocity = k.TryGetProperty("up_velocity", out var up) ? ReadVector(up, Vector2.Zero) : Vector2.Zero,
                RightVelocity = k.TryGetProperty("right_velocity", out var right) ? ReadVector(right, Vector2.Zero) : Vector2.Zero,
                DownVelocity = k.TryGetProperty("down_velocity", out var down) ? ReadVector(down, Vector2.Zero) : Vector2.Zero,
                LeftVelocity = k.TryGetProperty("left_velocity", out var left) ? ReadVector(left, Vector2.Zero) : Vector2.Zero
            });
            registry.AddComponent(entity, new FacingComponent { Direction = Vector2.UnitY * -1 });
        }
    }

    private static Vector2 ReadVector(JsonElement value, Vector2 fallback)
    {
        if (value.ValueKind == JsonValueKind.Undefined)
            return fallback;
        var x = value.TryGetProperty("x", out var xe) ? ReadCoordinate(xe) : fallback.X;
        var y = value.TryGetProperty("y", out var ye) ? ReadCoordinate(ye) : fallback.Y;
        return new Vector2((float)x, (float)y);
    }

    private static double ReadCoordinate(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number)
            return value.GetDouble();
        if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("random", out var range))
        {
            var values = range.EnumerateArray().Select(item => item.GetInt32()).ToArray();
            if (values.Length != 2)
                throw new InvalidDataException("Random coordinate must contain a two-value range.");
            return Random.Shared.Next(values[0], values[1] + 1);
        }
        throw new InvalidDataException("Coordinate must be a number or random range.");
    }
}

public sealed record CollisionEvent(EntityHandle A, EntityHandle B);
