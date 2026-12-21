using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TwoDGameEngine.Core;

public sealed class LevelJsonExporter
{
    public string Export(LevelDefinition level)
    {
        var root = new JsonObject
        {
            ["format_version"] = 1,
            ["name"] = level.Name,
            ["map_width"] = level.MapWidth,
            ["map_height"] = level.MapHeight,
            ["physics"] = new JsonObject { ["gravity_y"] = level.Physics?.GravityY ?? 0 },
            ["assets"] = new JsonArray(level.Assets.Select(Asset).ToArray()),
            ["entities"] = new JsonArray(level.Entities.Select(Entity).ToArray())
        };

        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    private static JsonNode Asset(LevelAssetDefinition asset)
    {
        var result = new JsonObject
        {
            ["type"] = asset.Type,
            ["id"] = asset.Id,
            ["file"] = asset.File
        };
        if (asset.FontSize is not null)
            result["font_size"] = asset.FontSize;
        return result;
    }

    private static JsonNode Entity(LevelEntityDefinition entity)
    {
        var components = new JsonObject
        {
            ["transform"] = new JsonObject
            {
                ["position"] = Vector(entity.Position),
                ["scale"] = Vector(entity.Scale ?? Vector2.One),
                ["rotation"] = entity.Rotation
            }
        };

        if (entity.Sprite is not null)
        {
            components["sprite"] = new JsonObject
            {
                ["texture_asset_id"] = entity.Sprite.TextureAssetId,
                ["width"] = entity.Sprite.Width,
                ["height"] = entity.Sprite.Height,
                ["z_index"] = entity.Sprite.ZIndex,
                ["fixed"] = entity.Sprite.Fixed,
                ["src_rect_x"] = entity.Sprite.SourceX,
                ["src_rect_y"] = entity.Sprite.SourceY
            };
        }
        if (entity.PhysicsBody is not null)
        {
            components["physics_body"] = new JsonObject
            {
                ["type"] = entity.PhysicsBody.Type.ToString(),
                ["mass"] = entity.PhysicsBody.Mass,
                ["linear_damping"] = entity.PhysicsBody.LinearDamping,
                ["angular_damping"] = entity.PhysicsBody.AngularDamping,
                ["gravity_scale"] = entity.PhysicsBody.GravityScale,
                ["velocity"] = Vector(entity.PhysicsBody.Velocity ?? Vector2.Zero),
                ["angular_velocity"] = entity.PhysicsBody.AngularVelocity
            };
        }
        if (entity.PhysicsShape is not null)
        {
            components["physics_shape"] = new JsonObject
            {
                ["type"] = entity.PhysicsShape.Type.ToString(),
                ["width"] = entity.PhysicsShape.Width,
                ["height"] = entity.PhysicsShape.Height,
                ["radius"] = entity.PhysicsShape.Radius,
                ["vertices"] = entity.PhysicsShape.Vertices is null
                    ? new JsonArray()
                    : new JsonArray(entity.PhysicsShape.Vertices.Select(v => (JsonNode)Vector(v)).ToArray())
            };
        }
        if (entity.PhysicsMaterial is not null)
        {
            components["physics_material"] = new JsonObject
            {
                ["friction"] = entity.PhysicsMaterial.Friction,
                ["restitution"] = entity.PhysicsMaterial.Restitution
            };
        }
        if (entity.RigidBody is not null)
            components["rigidbody"] = new JsonObject { ["velocity"] = Vector(entity.RigidBody.Velocity) };
        if (entity.Animation is not null)
            components["animation"] = new JsonObject
            {
                ["num_frames"] = entity.Animation.NumFrames,
                ["speed_rate"] = entity.Animation.SpeedRate
            };
        if (entity.BoxCollider is not null)
            components["boxcollider"] = new JsonObject
            {
                ["width"] = entity.BoxCollider.Width,
                ["height"] = entity.BoxCollider.Height,
                ["offset"] = Vector(entity.BoxCollider.Offset ?? Vector2.Zero)
            };
        if (entity.Health is not null)
            components["health"] = new JsonObject { ["health_percentage"] = entity.Health.HealthPercentage };
        if (entity.ProjectileEmitter is not null)
            components["projectile_emitter"] = new JsonObject
            {
                ["projectile_velocity"] = Vector(entity.ProjectileEmitter.ProjectileVelocity),
                ["repeat_frequency"] = entity.ProjectileEmitter.RepeatFrequency,
                ["projectile_duration"] = entity.ProjectileEmitter.ProjectileDuration,
                ["hit_percent_damage"] = entity.ProjectileEmitter.HitPercentDamage,
                ["friendly"] = entity.ProjectileEmitter.Friendly
            };
        if (entity.KeyboardController is not null)
            components["keyboard_controller"] = new JsonObject
            {
                ["up_velocity"] = Vector(entity.KeyboardController.UpVelocity),
                ["right_velocity"] = Vector(entity.KeyboardController.RightVelocity),
                ["down_velocity"] = Vector(entity.KeyboardController.DownVelocity),
                ["left_velocity"] = Vector(entity.KeyboardController.LeftVelocity)
            };
        if (entity.CameraFollow)
            components["camera_follow"] = new JsonObject { ["follow"] = true };

        var result = new JsonObject { ["components"] = components };
        if (entity.Tag is not null)
            result["tag"] = entity.Tag;
        if (entity.Group is not null)
            result["group"] = entity.Group;
        return result;
    }

    private static JsonObject Vector(Vector2 value) => new()
    {
        ["x"] = value.X,
        ["y"] = value.Y
    };
}
