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
    public float PhysicsFixedTimeStep { get; set; } = 1f / 60f;
    public float PhysicsGravityY { get; set; }
    public int PhysicsSolverIterations { get; set; } = 8;
    public float PhysicsMaxLinearSpeed { get; set; } = 1800;
    public float PhysicsMaxAngularSpeed { get; set; } = 25;

    private float elapsed;
    private float physicsAccumulator;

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
        physicsAccumulator = Math.Min(physicsAccumulator + Math.Max(0, deltaSeconds), PhysicsFixedTimeStep * 5);
        while (physicsAccumulator >= PhysicsFixedTimeStep)
        {
            PhysicsStep(PhysicsFixedTimeStep);
            physicsAccumulator -= PhysicsFixedTimeStep;
        }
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
            if (Registry.HasComponent<PhysicsBodyComponent>(entity))
                continue;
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

    private void PhysicsStep(float deltaSeconds)
    {
        foreach (var entity in Registry.Query<TransformComponent, PhysicsBodyComponent, PhysicsShapeComponent>())
        {
            var transform = Registry.GetComponent<TransformComponent>(entity);
            var body = Registry.GetComponent<PhysicsBodyComponent>(entity);
            var shape = Registry.GetComponent<PhysicsShapeComponent>(entity);

            if (body.BodyType == PhysicsBodyType.Dynamic)
            {
                if (body.MomentOfInertia <= 0)
                {
                    body.MomentOfInertia = CalculateMomentOfInertia(body.Mass, shape);
                }
                body.InverseMomentOfInertia = body.MomentOfInertia > 0 ? 1 / body.MomentOfInertia : 0;

                body.AccumulatedForce.Y += body.Mass * PhysicsGravityY * body.GravityScale;
                if (body.Mass > 0)
                    body.Velocity += body.AccumulatedForce / body.Mass * deltaSeconds;
                if (body.InverseMomentOfInertia > 0)
                    body.AngularVelocity += body.AccumulatedTorque * body.InverseMomentOfInertia * deltaSeconds;
                body.Velocity *= MathF.Max(0, 1 - body.LinearDamping * deltaSeconds);
                body.AngularVelocity *= MathF.Max(0, 1 - body.AngularDamping * deltaSeconds);
                if (body.Velocity.LengthSquared() > PhysicsMaxLinearSpeed * PhysicsMaxLinearSpeed)
                    body.Velocity = Vector2.Normalize(body.Velocity) * PhysicsMaxLinearSpeed;
                body.AngularVelocity = Math.Clamp(body.AngularVelocity, -PhysicsMaxAngularSpeed, PhysicsMaxAngularSpeed);
                body.AccumulatedForce = Vector2.Zero;
                body.AccumulatedTorque = 0;
            }

            if (body.BodyType != PhysicsBodyType.Static)
            {
                transform.Position += body.Velocity * deltaSeconds;
                transform.Rotation += body.AngularVelocity * deltaSeconds;
                Registry.AddComponent(entity, transform);
                Registry.AddComponent(entity, body);
            }
        }

        var entities = Registry.Query<TransformComponent, PhysicsBodyComponent, PhysicsShapeComponent>().ToArray();
        var contacts = new List<(EntityHandle A, EntityHandle B)>();
        for (var i = 0; i < entities.Length; i++)
        {
            for (var j = i + 1; j < entities.Length; j++)
            {
                var aTransform = Registry.GetComponent<TransformComponent>(entities[i]);
                var bTransform = Registry.GetComponent<TransformComponent>(entities[j]);
                var aShape = Registry.GetComponent<PhysicsShapeComponent>(entities[i]);
                var bShape = Registry.GetComponent<PhysicsShapeComponent>(entities[j]);
                if (TryGetCollision(aTransform, aShape, bTransform, bShape, out _, out _))
                    contacts.Add((entities[i], entities[j]));
            }
        }

        var solverIterations = Math.Clamp(PhysicsSolverIterations, 1, 20);
        for (var iteration = 0; iteration < solverIterations; iteration++)
        {
            foreach (var contact in contacts)
                ResolvePhysicsPair(contact.A, contact.B);
        }
    }

    private static float CalculateMomentOfInertia(float mass, PhysicsShapeComponent shape)
    {
        if (mass <= 0)
            return 0;

        return shape.ShapeType switch
        {
            PhysicsShapeType.Circle => 0.5f * mass * shape.Radius * shape.Radius,
            PhysicsShapeType.Box => mass * (shape.Width * shape.Width + shape.Height * shape.Height) / 12,
            PhysicsShapeType.Polygon when shape.Vertices is { Length: >= 3 } =>
                CalculatePolygonMomentOfInertia(mass, shape.Vertices),
            _ => 0
        };
    }

    private static float CalculatePolygonMomentOfInertia(float mass, IReadOnlyList<Vector2> vertices)
    {
        var centroid = Vector2.Zero;
        var twiceArea = 0f;
        for (var i = 0; i < vertices.Count; i++)
        {
            var current = vertices[i];
            var next = vertices[(i + 1) % vertices.Count];
            var cross = current.X * next.Y - next.X * current.Y;
            twiceArea += cross;
            centroid += (current + next) * cross;
        }
        if (MathF.Abs(twiceArea) < 0.0001f)
            return 0;
        centroid /= (3 * twiceArea);

        var numerator = 0f;
        var orientation = twiceArea < 0 ? -1 : 1;
        var absoluteArea = MathF.Abs(twiceArea) / 2;
        for (var i = 0; i < vertices.Count; i++)
        {
            var current = vertices[i] - centroid;
            var next = vertices[(i + 1) % vertices.Count] - centroid;
            var cross = current.X * next.Y - next.X * current.Y;
            numerator += cross * (current.LengthSquared() + Vector2.Dot(current, next) + next.LengthSquared());
        }
        if (MathF.Abs(absoluteArea) < 0.0001f)
            return 0;
        return mass * orientation * numerator / (6 * absoluteArea);
    }

    private void ResolvePhysicsPair(EntityHandle aEntity, EntityHandle bEntity)
    {
        var aTransform = Registry.GetComponent<TransformComponent>(aEntity);
        var bTransform = Registry.GetComponent<TransformComponent>(bEntity);
        var aBody = Registry.GetComponent<PhysicsBodyComponent>(aEntity);
        var bBody = Registry.GetComponent<PhysicsBodyComponent>(bEntity);
        var aShape = Registry.GetComponent<PhysicsShapeComponent>(aEntity);
        var bShape = Registry.GetComponent<PhysicsShapeComponent>(bEntity);

        if (!TryGetCollision(aTransform, aShape, bTransform, bShape, out var normal, out var penetration))
            return;

        var inverseMassA = aBody.BodyType == PhysicsBodyType.Dynamic && aBody.Mass > 0 ? 1 / aBody.Mass : 0;
        var inverseMassB = bBody.BodyType == PhysicsBodyType.Dynamic && bBody.Mass > 0 ? 1 / bBody.Mass : 0;
        var inverseMassSum = inverseMassA + inverseMassB;
        if (inverseMassSum <= 0)
            return;

        var correction = penetration * 0.8f / inverseMassSum;
        aTransform.Position -= normal * correction * inverseMassA;
        bTransform.Position += normal * correction * inverseMassB;

        var aCenter = GetShapeCenter(aTransform, aShape);
        var bCenter = GetShapeCenter(bTransform, bShape);
        var contact = GetContactPoint(aCenter, bCenter, normal, aShape, bShape);
        var rA = contact - aCenter;
        var rB = contact - bCenter;
        var inverseInertiaA = aBody.BodyType == PhysicsBodyType.Dynamic ? aBody.InverseMomentOfInertia : 0;
        var inverseInertiaB = bBody.BodyType == PhysicsBodyType.Dynamic ? bBody.InverseMomentOfInertia : 0;

        var angularVelocityA = new Vector2(-aBody.AngularVelocity * rA.Y, aBody.AngularVelocity * rA.X);
        var angularVelocityB = new Vector2(-bBody.AngularVelocity * rB.Y, bBody.AngularVelocity * rB.X);
        var relativeVelocity = bBody.Velocity + angularVelocityB - aBody.Velocity - angularVelocityA;
        var velocityAlongNormal = Vector2.Dot(relativeVelocity, normal);
        if (velocityAlongNormal < 0)
        {
            var aMaterial = Registry.TryGetComponent<PhysicsMaterialComponent>(aEntity, out var am) ? am : default;
            var bMaterial = Registry.TryGetComponent<PhysicsMaterialComponent>(bEntity, out var bm) ? bm : default;
            var restitution = MathF.Min(aMaterial.Restitution, bMaterial.Restitution);
            var rACrossNormal = Cross(rA, normal);
            var rBCrossNormal = Cross(rB, normal);
            var normalDenominator = inverseMassSum +
                                     rACrossNormal * rACrossNormal * inverseInertiaA +
                                     rBCrossNormal * rBCrossNormal * inverseInertiaB;
            var impulseMagnitude = -(1 + restitution) * velocityAlongNormal / normalDenominator;
            var impulse = normal * impulseMagnitude;
            aBody.Velocity -= impulse * inverseMassA;
            bBody.Velocity += impulse * inverseMassB;
            if (inverseInertiaA > 0)
                aBody.AngularVelocity -= Cross(rA, impulse) * inverseInertiaA;
            if (inverseInertiaB > 0)
                bBody.AngularVelocity += Cross(rB, impulse) * inverseInertiaB;

            angularVelocityA = new Vector2(-aBody.AngularVelocity * rA.Y, aBody.AngularVelocity * rA.X);
            angularVelocityB = new Vector2(-bBody.AngularVelocity * rB.Y, bBody.AngularVelocity * rB.X);
            relativeVelocity = bBody.Velocity + angularVelocityB - aBody.Velocity - angularVelocityA;
            var tangent = new Vector2(-normal.Y, normal.X);
            if (tangent.LengthSquared() > 0)
            {
                tangent = Vector2.Normalize(tangent);
                var rACrossTangent = Cross(rA, tangent);
                var rBCrossTangent = Cross(rB, tangent);
                var tangentDenominator = inverseMassSum +
                                          rACrossTangent * rACrossTangent * inverseInertiaA +
                                          rBCrossTangent * rBCrossTangent * inverseInertiaB;
                var tangentMagnitude = -Vector2.Dot(relativeVelocity, tangent) / tangentDenominator;
                var friction = MathF.Sqrt(aMaterial.Friction * bMaterial.Friction);
                tangentMagnitude = Math.Clamp(tangentMagnitude, -impulseMagnitude * friction, impulseMagnitude * friction);
                var tangentImpulse = tangent * tangentMagnitude;
                aBody.Velocity -= tangentImpulse * inverseMassA;
                bBody.Velocity += tangentImpulse * inverseMassB;
                if (inverseInertiaA > 0)
                    aBody.AngularVelocity -= Cross(rA, tangentImpulse) * inverseInertiaA;
                if (inverseInertiaB > 0)
                    bBody.AngularVelocity += Cross(rB, tangentImpulse) * inverseInertiaB;
            }
        }

        Registry.AddComponent(aEntity, aTransform);
        Registry.AddComponent(bEntity, bTransform);
        Registry.AddComponent(aEntity, aBody);
        Registry.AddComponent(bEntity, bBody);
    }

    private static Vector2 GetShapeCenter(TransformComponent transform, PhysicsShapeComponent shape)
    {
        if (shape.ShapeType == PhysicsShapeType.Polygon)
            return transform.Position;
        return shape.ShapeType == PhysicsShapeType.Circle
            ? transform.Position + new Vector2(shape.Radius, shape.Radius)
            : transform.Position + new Vector2(shape.Width / 2, shape.Height / 2);
    }

    private static Vector2 GetContactPoint(
        Vector2 aCenter,
        Vector2 bCenter,
        Vector2 normal,
        PhysicsShapeComponent aShape,
        PhysicsShapeComponent bShape)
    {
        var aExtent = GetNormalExtent(aCenter, normal, aShape);
        var bExtent = GetNormalExtent(bCenter, -normal, bShape);
        var aSurface = aCenter + normal * aExtent;
        var bSurface = bCenter - normal * bExtent;
        return (aSurface + bSurface) / 2;
    }

    private static float GetNormalExtent(Vector2 center, Vector2 normal, PhysicsShapeComponent shape)
    {
        if (shape.ShapeType == PhysicsShapeType.Circle)
            return shape.Radius;
        if (shape.ShapeType == PhysicsShapeType.Polygon)
            return shape.Vertices?.Select(vertex => Vector2.Dot(vertex, normal)).DefaultIfEmpty(0).Max() ?? 0;
        return MathF.Abs(normal.X) * shape.Width / 2 + MathF.Abs(normal.Y) * shape.Height / 2;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    private static bool TryGetCollision(
        TransformComponent aTransform,
        PhysicsShapeComponent aShape,
        TransformComponent bTransform,
        PhysicsShapeComponent bShape,
        out Vector2 normal,
        out float penetration)
    {
        normal = Vector2.Zero;
        penetration = 0;

        if (aShape.ShapeType == PhysicsShapeType.Polygon ||
            bShape.ShapeType == PhysicsShapeType.Polygon ||
            (aShape.ShapeType == PhysicsShapeType.Polygon && bShape.ShapeType == PhysicsShapeType.Box) ||
            (aShape.ShapeType == PhysicsShapeType.Box && bShape.ShapeType == PhysicsShapeType.Polygon))
        {
            if (aShape.ShapeType == PhysicsShapeType.Circle && bShape.ShapeType == PhysicsShapeType.Polygon)
                return TryGetCirclePolygonCollision(aTransform, aShape, bTransform, bShape, out normal, out penetration);
            if (aShape.ShapeType == PhysicsShapeType.Polygon && bShape.ShapeType == PhysicsShapeType.Circle)
            {
                var collides = TryGetCirclePolygonCollision(bTransform, bShape, aTransform, aShape, out normal, out penetration);
                normal = -normal;
                return collides;
            }
            if (aShape.ShapeType == PhysicsShapeType.Polygon || bShape.ShapeType == PhysicsShapeType.Polygon)
                return TryGetPolygonCollision(aTransform, aShape, bTransform, bShape, out normal, out penetration);
        }

        if (aShape.ShapeType == PhysicsShapeType.Circle && bShape.ShapeType == PhysicsShapeType.Circle)
        {
            var aCenter = aTransform.Position + new Vector2(aShape.Radius, aShape.Radius);
            var bCenter = bTransform.Position + new Vector2(bShape.Radius, bShape.Radius);
            var delta = bCenter - aCenter;
            var radiusSum = aShape.Radius + bShape.Radius;
            var circleDistanceSquared = delta.LengthSquared();
            if (circleDistanceSquared >= radiusSum * radiusSum)
                return false;
            var distance = MathF.Sqrt(circleDistanceSquared);
            normal = distance > 0.0001f ? delta / distance : new Vector2(1, 0);
            penetration = radiusSum - distance;
            return true;
        }

        if (aShape.ShapeType == PhysicsShapeType.Box && bShape.ShapeType == PhysicsShapeType.Box)
        {
            var aLeft = aTransform.Position.X;
            var aTop = aTransform.Position.Y;
            var bLeft = bTransform.Position.X;
            var bTop = bTransform.Position.Y;
            var overlapX = MathF.Min(aLeft + aShape.Width, bLeft + bShape.Width) - MathF.Max(aLeft, bLeft);
            var overlapY = MathF.Min(aTop + aShape.Height, bTop + bShape.Height) - MathF.Max(aTop, bTop);
            if (overlapX <= 0 || overlapY <= 0)
                return false;
            if (overlapX < overlapY)
            {
                normal = bLeft + bShape.Width / 2 > aLeft + aShape.Width / 2 ? new Vector2(1, 0) : new Vector2(-1, 0);
                penetration = overlapX;
            }
            else
            {
                normal = bTop + bShape.Height / 2 > aTop + aShape.Height / 2 ? new Vector2(0, 1) : new Vector2(0, -1);
                penetration = overlapY;
            }
            return true;
        }

        TransformComponent boxTransform;
        PhysicsShapeComponent boxShape;
        TransformComponent circleTransform;
        PhysicsShapeComponent circleShape;
        if (aShape.ShapeType == PhysicsShapeType.Box && bShape.ShapeType == PhysicsShapeType.Circle)
        {
            boxTransform = aTransform;
            boxShape = aShape;
            circleTransform = bTransform;
            circleShape = bShape;
        }
        else if (aShape.ShapeType == PhysicsShapeType.Circle && bShape.ShapeType == PhysicsShapeType.Box)
        {
            boxTransform = bTransform;
            boxShape = bShape;
            circleTransform = aTransform;
            circleShape = aShape;
        }
        else
        {
            return false;
        }

        var circleCenter = circleTransform.Position + new Vector2(circleShape.Radius, circleShape.Radius);
        var closest = new Vector2(
            Math.Clamp(circleCenter.X, boxTransform.Position.X, boxTransform.Position.X + boxShape.Width),
            Math.Clamp(circleCenter.Y, boxTransform.Position.Y, boxTransform.Position.Y + boxShape.Height));
        var fromBoxToCircle = circleCenter - closest;
        var boxCircleDistanceSquared = fromBoxToCircle.LengthSquared();
        if (boxCircleDistanceSquared >= circleShape.Radius * circleShape.Radius)
            return false;

        if (boxCircleDistanceSquared > 0.0001f)
        {
            var distance = MathF.Sqrt(boxCircleDistanceSquared);
            var boxToCircleNormal = fromBoxToCircle / distance;
            normal = aShape.ShapeType == PhysicsShapeType.Box ? boxToCircleNormal : -boxToCircleNormal;
            penetration = circleShape.Radius - distance;
        }
        else
        {
            var left = circleCenter.X - boxTransform.Position.X;
            var right = boxTransform.Position.X + boxShape.Width - circleCenter.X;
            var top = circleCenter.Y - boxTransform.Position.Y;
            var bottom = boxTransform.Position.Y + boxShape.Height - circleCenter.Y;
            var minimum = MathF.Min(MathF.Min(left, right), MathF.Min(top, bottom));
            normal = minimum == left ? new Vector2(-1, 0) : minimum == right ? new Vector2(1, 0) :
                     minimum == top ? new Vector2(0, -1) : new Vector2(0, 1);
            if (aShape.ShapeType == PhysicsShapeType.Circle)
                normal = -normal;
            penetration = circleShape.Radius + minimum;
        }
        return true;
    }

        private static bool TryGetPolygonCollision(
            TransformComponent aTransform,
            PhysicsShapeComponent aShape,
            TransformComponent bTransform,
            PhysicsShapeComponent bShape,
            out Vector2 normal,
            out float penetration)
        {
            normal = Vector2.Zero;
            penetration = float.PositiveInfinity;

            var aVertices = GetCollisionVertices(aTransform, aShape);
            var bVertices = GetCollisionVertices(bTransform, bShape);
            if (aVertices.Length < 2 || bVertices.Length < 2)
                return false;

            var centerA = GetCollisionCenter(aTransform, aShape);
            var centerB = GetCollisionCenter(bTransform, bShape);
            var centerDelta = centerB - centerA;

            foreach (var vertices in new[] { aVertices, bVertices })
            {
                for (var i = 0; i < vertices.Length; i++)
                {
                    var edge = vertices[(i + 1) % vertices.Length] - vertices[i];
                    var axis = new Vector2(-edge.Y, edge.X);
                    if (axis.LengthSquared() < 0.0001f)
                        continue;
                    axis = Vector2.Normalize(axis);
                    Project(aVertices, axis, out var aMin, out var aMax);
                    Project(bVertices, axis, out var bMin, out var bMax);
                    var overlap = MathF.Min(aMax, bMax) - MathF.Max(aMin, bMin);
                    if (overlap <= 0)
                        return false;
                    if (overlap < penetration)
                    {
                        penetration = overlap;
                        normal = Vector2.Dot(centerDelta, axis) < 0 ? -axis : axis;
                    }
                }
            }
            return penetration < float.PositiveInfinity;
        }

        private static bool TryGetCirclePolygonCollision(
            TransformComponent circleTransform,
            PhysicsShapeComponent circleShape,
            TransformComponent polygonTransform,
            PhysicsShapeComponent polygonShape,
            out Vector2 normal,
            out float penetration)
        {
            normal = Vector2.Zero;
            penetration = 0;
            var circleCenter = circleTransform.Position + new Vector2(circleShape.Radius, circleShape.Radius);
            var vertices = GetCollisionVertices(polygonTransform, polygonShape);
            if (vertices.Length < 3)
                return false;

            var closest = vertices[0];
            var closestDistanceSquared = (closest - circleCenter).LengthSquared();
            var inside = true;
            var closestEdgeNormal = Vector2.Zero;
            var closestEdgeDistance = float.PositiveInfinity;
            for (var i = 0; i < vertices.Length; i++)
            {
                var a = vertices[i];
                var b = vertices[(i + 1) % vertices.Length];
                var ab = b - a;
                var t = Math.Clamp(Vector2.Dot(circleCenter - a, ab) / ab.LengthSquared(), 0, 1);
                var point = a + ab * t;
                var distanceSquared = (point - circleCenter).LengthSquared();
                if (distanceSquared < closestDistanceSquared)
                {
                    closest = point;
                    closestDistanceSquared = distanceSquared;
                }

                var edgeNormal = Vector2.Normalize(new Vector2(-ab.Y, ab.X));
                var signedDistance = Vector2.Dot(circleCenter - a, edgeNormal);
                if (signedDistance > 0)
                    inside = false;
                if (MathF.Abs(signedDistance) < closestEdgeDistance)
                {
                    closestEdgeDistance = MathF.Abs(signedDistance);
                    closestEdgeNormal = edgeNormal;
                }
            }

            var distance = MathF.Sqrt(closestDistanceSquared);
            if (inside)
            {
                normal = Vector2.Normalize(closest - circleCenter);
                penetration = circleShape.Radius + distance;
                return penetration > 0;
            }

            if (distance >= circleShape.Radius)
                return false;
            normal = distance > 0.0001f
                ? Vector2.Normalize(closest - circleCenter)
                : closestEdgeNormal;
            penetration = circleShape.Radius - distance;
            return true;
        }

        private static Vector2[] GetCollisionVertices(TransformComponent transform, PhysicsShapeComponent shape)
        {
            if (shape.ShapeType == PhysicsShapeType.Polygon)
            {
                if (shape.Vertices is not { Length: >= 3 })
                    return Array.Empty<Vector2>();
                return shape.Vertices.Select(vertex => Rotate(vertex, transform.Rotation) + transform.Position).ToArray();
            }
            if (shape.ShapeType == PhysicsShapeType.Box)
            {
                var center = transform.Position + new Vector2(shape.Width / 2, shape.Height / 2);
                var half = new Vector2(shape.Width / 2, shape.Height / 2);
                return new[]
                {
                    Rotate(new Vector2(-half.X, -half.Y), transform.Rotation) + center,
                    Rotate(new Vector2(half.X, -half.Y), transform.Rotation) + center,
                    Rotate(new Vector2(half.X, half.Y), transform.Rotation) + center,
                    Rotate(new Vector2(-half.X, half.Y), transform.Rotation) + center
                };
            }
            return Array.Empty<Vector2>();
        }

        private static Vector2 GetCollisionCenter(TransformComponent transform, PhysicsShapeComponent shape)
        {
            return shape.ShapeType == PhysicsShapeType.Polygon
                ? transform.Position
                : transform.Position + new Vector2(shape.Width / 2, shape.Height / 2);
        }

        private static void Project(IReadOnlyList<Vector2> vertices, Vector2 axis, out float min, out float max)
        {
            min = float.PositiveInfinity;
            max = float.NegativeInfinity;
            foreach (var vertex in vertices)
            {
                var projection = Vector2.Dot(vertex, axis);
                min = MathF.Min(min, projection);
                max = MathF.Max(max, projection);
            }
        }

        private static Vector2 Rotate(Vector2 vector, float angle)
        {
            var cosine = MathF.Cos(angle);
            var sine = MathF.Sin(angle);
            return new Vector2(vector.X * cosine - vector.Y * sine, vector.X * sine + vector.Y * cosine);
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
        var velocity = facing * projectileSpeed;
        if (Registry.TryGetComponent<SpriteComponent>(player, out var sprite))
            transform.Position += new Vector2(transform.Scale.X * sprite.Width / 2, transform.Scale.Y * sprite.Height / 2);
        SpawnProjectile(transform.Position, velocity, emitter);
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
            // Camera state is kept by the MonoGame host from this followed entity.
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
