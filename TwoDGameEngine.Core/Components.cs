using System.Numerics;

namespace TwoDGameEngine.Core;

public struct TransformComponent
{
    public Vector2 Position;
    public Vector2 Scale;
    public float Rotation;
}

public struct RigidBodyComponent { public Vector2 Velocity; }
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
