using System.Numerics;

namespace TwoDGameEngine.Core;

public struct TransformComponent
{
    public Vector2 Position;
    public Vector2 Scale;
    public float Rotation;
}

public struct RigidBodyComponent { public Vector2 Velocity; }
public enum PhysicsBodyType
{
    Static,
    Kinematic,
    Dynamic
}

public enum PhysicsShapeType
{
    Circle,
    Box,
    Polygon
}

public struct PhysicsBodyComponent
{
    public PhysicsBodyType BodyType;
    public float Mass;
    public float LinearDamping;
    public float AngularDamping;
    public float GravityScale;
    public Vector2 Velocity;
    public float AngularVelocity;
    public Vector2 AccumulatedForce;
    public float AccumulatedTorque;
    public float MomentOfInertia;
    public float InverseMomentOfInertia;

    public void AddForce(Vector2 force)
    {
        if (BodyType != PhysicsBodyType.Static)
            AccumulatedForce += force;
    }

    public void AddTorque(float torque)
    {
        if (BodyType != PhysicsBodyType.Static)
            AccumulatedTorque += torque;
    }

    public void ApplyLinearImpulse(Vector2 impulse)
    {
        if (BodyType != PhysicsBodyType.Static && Mass > 0)
            Velocity += impulse / Mass;
    }

    public void ApplyAngularImpulse(float impulse)
    {
        if (BodyType != PhysicsBodyType.Static && InverseMomentOfInertia > 0)
            AngularVelocity += impulse * InverseMomentOfInertia;
    }

    public void ApplyImpulseAtPoint(Vector2 impulse, Vector2 worldOffset)
    {
        if (BodyType == PhysicsBodyType.Static)
            return;
        if (Mass > 0)
            Velocity += impulse / Mass;
        if (InverseMomentOfInertia > 0)
            AngularVelocity += (worldOffset.X * impulse.Y - worldOffset.Y * impulse.X) * InverseMomentOfInertia;
    }
}

public struct PhysicsShapeComponent
{
    public PhysicsShapeType ShapeType;
    public float Width;
    public float Height;
    public float Radius;
    public Vector2[]? Vertices;
}

public struct PhysicsMaterialComponent
{
    public float Friction;
    public float Restitution;
}
public struct SpriteComponent
{
    public string AssetId = "";
    public int Width;
    public int Height;
    public int ZIndex;
    public bool Fixed;
    public int SourceX;
    public int SourceY;
    public bool FlipHorizontal;
    public bool FlipVertical;
    public SpriteComponent() { }
}
public struct AnimationComponent { public int NumFrames; public float SpeedRate; public int CurrentFrame; public float Accumulator; }
public struct BoxColliderComponent { public int Width; public int Height; public Vector2 Offset; }
public struct HealthComponent { public int HealthPercentage; }
public struct ProjectileComponent { public bool IsFriendly; public int HitPercentDamage; public float Duration; public float StartTime; }
public struct ProjectileEmitterComponent
{
    public Vector2 ProjectileVelocity;
    public float RepeatFrequency;
    public float ProjectileDuration;
    public int HitPercentDamage;
    public bool IsFriendly;
    public float LastEmissionTime;
}
public struct KeyboardControlledComponent
{
    public Vector2 UpVelocity;
    public Vector2 RightVelocity;
    public Vector2 DownVelocity;
    public Vector2 LeftVelocity;
}
public struct CameraFollowComponent { }
public struct FacingComponent
{
    public Vector2 Direction;
}
