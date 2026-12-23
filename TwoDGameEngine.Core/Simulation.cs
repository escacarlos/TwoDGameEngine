using System.Numerics;

namespace TwoDGameEngine.Core;

public sealed class Simulation
{
    public Registry Registry { get; }
    public EventBus Events { get; } = new();
    public int MapWidth { get; set; }
    public int MapHeight { get; set; }
    public int WindowWidth { get; set; }
    public int WindowHeight { get; set; }
    public int Score { get; private set; }

    private float elapsed;

    public Simulation(Registry registry)
    {
        Registry = registry;
        Events.Subscribe<CollisionEvent>(OnCollision);
    }

    public void Update(float deltaSeconds)
    {
        elapsed += deltaSeconds;
        Movement(deltaSeconds);
        Animation(deltaSeconds);
        Collisions();
        Events.Process();
        Projectiles(deltaSeconds);
        Camera();
        Registry.Update();
        Events.Clear();
    }

    private void Movement(float deltaSeconds)
    {
        foreach (var entity in Registry.Query<TransformComponent, RigidBodyComponent>())
        {
            var transform = Registry.GetComponent<TransformComponent>(entity);
            var rigidBody = Registry.GetComponent<RigidBodyComponent>(entity);
            transform.Position += rigidBody.Velocity * deltaSeconds;
            if (Registry.HasTag(entity, "player"))
            {
                transform.Position.X = Math.Clamp(transform.Position.X, 10, Math.Max(10, MapWidth - 50));
                transform.Position.Y = Math.Clamp(transform.Position.Y, 10, Math.Max(10, MapHeight - 50));
            }
            else if (transform.Position.X < -200 || transform.Position.X > MapWidth + 200 ||
                     transform.Position.Y < -200 || transform.Position.Y > MapHeight + 200)
            {
                Registry.KillEntity(entity);
                continue;
            }
            Registry.AddComponent(entity, transform);
        }
    }

    private void Animation(float deltaSeconds)
    {
        foreach (var entity in Registry.Query<SpriteComponent, AnimationComponent>())
        {
            var sprite = Registry.GetComponent<SpriteComponent>(entity);
            var animation = Registry.GetComponent<AnimationComponent>(entity);
            animation.Accumulator += deltaSeconds * animation.SpeedRate;
            if (animation.Accumulator >= 1)
            {
                animation.Accumulator -= 1;
                animation.CurrentFrame = (animation.CurrentFrame + 1) % Math.Max(1, animation.NumFrames);
                sprite.SourceX = animation.CurrentFrame * sprite.Width;
            }
            Registry.AddComponent(entity, animation);
            Registry.AddComponent(entity, sprite);
        }
    }

    private void Collisions()
    {
        var entities = Registry.Query<TransformComponent, BoxColliderComponent>().ToArray();
        for (var i = 0; i < entities.Length; i++)
        {
            var a = entities[i];
            var at = Registry.GetComponent<TransformComponent>(a);
            var ac = Registry.GetComponent<BoxColliderComponent>(a);
            var ax = at.Position.X + ac.Offset.X;
            var ay = at.Position.Y + ac.Offset.Y;
            for (var j = i + 1; j < entities.Length; j++)
            {
                var b = entities[j];
                var bt = Registry.GetComponent<TransformComponent>(b);
                var bc = Registry.GetComponent<BoxColliderComponent>(b);
                var bx = bt.Position.X + bc.Offset.X;
                var by = bt.Position.Y + bc.Offset.Y;
                if (ax < bx + bc.Width && ax + ac.Width > bx && ay < by + bc.Height && ay + ac.Height > by)
                    Events.Emit(new CollisionEvent(a, b));
            }
        }
    }

    private void Projectiles(float deltaSeconds)
    {
        foreach (var entity in Registry.Query<ProjectileComponent>())
        {
            var projectile = Registry.GetComponent<ProjectileComponent>(entity);
            if (elapsed - projectile.StartTime >= projectile.Duration)
                Registry.KillEntity(entity);
        }

        foreach (var entity in Registry.Query<ProjectileEmitterComponent, TransformComponent>())
        {
            var emitter = Registry.GetComponent<ProjectileEmitterComponent>(entity);
            if (emitter.RepeatFrequency <= 0 || elapsed - emitter.LastEmissionTime < emitter.RepeatFrequency)
                continue;
            var transform = Registry.GetComponent<TransformComponent>(entity);
            if (Registry.TryGetComponent<SpriteComponent>(entity, out var sprite))
                transform.Position += new Vector2(transform.Scale.X * sprite.Width / 2, transform.Scale.Y * sprite.Height / 2);
            SpawnProjectile(transform.Position, emitter.ProjectileVelocity, emitter);
            emitter.LastEmissionTime = elapsed;
            Registry.AddComponent(entity, emitter);
        }
    }

    public void SpawnPlayerProjectile(EntityHandle player)
    {
        if (!Registry.TryGetComponent<ProjectileEmitterComponent>(player, out var emitter) ||
            !Registry.TryGetComponent<TransformComponent>(player, out var transform))
            return;
        var facing = Registry.TryGetComponent<FacingComponent>(player, out var facingComponent)
            ? facingComponent.Direction
            : new Vector2(0, -1);
        if (facing.LengthSquared() < 0.001f)
            facing = new Vector2(0, -1);
        facing = Vector2.Normalize(facing);
        var projectileSpeed = Math.Max(Math.Abs(emitter.ProjectileVelocity.X), Math.Abs(emitter.ProjectileVelocity.Y));
        if (projectileSpeed <= 0)
            projectileSpeed = 200;
        SpawnProjectile(transform.Position, facing * projectileSpeed, emitter);
    }

    private void SpawnProjectile(Vector2 position, Vector2 velocity, ProjectileEmitterComponent emitter)
    {
        var projectile = Registry.CreateEntity();
        Registry.Group(projectile, "projectiles");
        Registry.AddComponent(projectile, new TransformComponent { Position = position, Scale = Vector2.One });
        Registry.AddComponent(projectile, new RigidBodyComponent { Velocity = velocity });
        Registry.AddComponent(projectile, new SpriteComponent { AssetId = "bullet-texture", Width = 4, Height = 4, ZIndex = 4 });
        Registry.AddComponent(projectile, new BoxColliderComponent { Width = 4, Height = 4 });
        Registry.AddComponent(projectile, new ProjectileComponent
        {
            IsFriendly = emitter.IsFriendly,
            HitPercentDamage = emitter.HitPercentDamage,
            Duration = emitter.ProjectileDuration,
            StartTime = elapsed
        });
    }

    private void Camera()
    {
        foreach (var entity in Registry.Query<CameraFollowComponent, TransformComponent>())
        {
        }
    }

    private void OnCollision(CollisionEvent collision)
    {
        var a = collision.A;
        var b = collision.B;
        if (!Registry.IsAlive(a) || !Registry.IsAlive(b))
            return;
        if (Registry.BelongsToGroup(a, "enemies") && Registry.BelongsToGroup(b, "obstacles"))
            ReverseEnemy(a);
        if (Registry.BelongsToGroup(b, "enemies") && Registry.BelongsToGroup(a, "obstacles"))
            ReverseEnemy(b);
        if (Registry.BelongsToGroup(a, "projectiles") && Registry.BelongsToGroup(b, "enemies"))
            Damage(a, b);
        if (Registry.BelongsToGroup(b, "projectiles") && Registry.BelongsToGroup(a, "enemies"))
            Damage(b, a);
        if (Registry.BelongsToGroup(a, "projectiles") && Registry.HasTag(b, "player"))
            Damage(a, b);
        if (Registry.BelongsToGroup(b, "projectiles") && Registry.HasTag(a, "player"))
            Damage(b, a);
    }

    private void ReverseEnemy(EntityHandle enemy)
    {
        if (!Registry.TryGetComponent<RigidBodyComponent>(enemy, out var body) ||
            !Registry.TryGetComponent<SpriteComponent>(enemy, out var sprite))
            return;
        body.Velocity *= -1;
        sprite.FlipHorizontal = !sprite.FlipHorizontal;
        Registry.AddComponent(enemy, body);
        Registry.AddComponent(enemy, sprite);
    }

    private void Damage(EntityHandle projectile, EntityHandle target)
    {
        if (!Registry.TryGetComponent<ProjectileComponent>(projectile, out var projectileData) ||
            !Registry.TryGetComponent<HealthComponent>(target, out var health))
            return;
        var expected = projectileData.IsFriendly ? Registry.BelongsToGroup(target, "enemies") : Registry.HasTag(target, "player");
        if (!expected)
            return;
        health.HealthPercentage -= projectileData.HitPercentDamage;
        Registry.AddComponent(target, health);
        if (health.HealthPercentage <= 0)
        {
            if (Registry.BelongsToGroup(target, "enemies"))
                Score++;
            Registry.KillEntity(target);
        }
        Registry.KillEntity(projectile);
    }
}
