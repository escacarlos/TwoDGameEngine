using System.Numerics;
using TwoDGameEngine.Core;

namespace TwoDGameEngine.MonoGame;

public static class Level3
{
    public static LevelDefinition Create()
    {
        var entities = new List<LevelEntityDefinition>
        {
            new(
                Position: new Vector2(0, 0),
                Sprite: new("impulse-background", 1280, 720, ZIndex: -10, Fixed: true)),
            new(
                Position: new Vector2(25, 625),
                PhysicsBody: new(PhysicsBodyType.Static, Mass: 0),
                PhysicsShape: new(PhysicsShapeType.Box, Width: 1230, Height: 50),
                PhysicsMaterial: new(Friction: 0.9f, Restitution: 0.1f)),
            new(
                Position: new Vector2(-25, 65),
                PhysicsBody: new(PhysicsBodyType.Static, Mass: 0),
                PhysicsShape: new(PhysicsShapeType.Box, Width: 50, Height: 520)),
            new(
                Position: new Vector2(1255, 65),
                PhysicsBody: new(PhysicsBodyType.Static, Mass: 0),
                PhysicsShape: new(PhysicsShapeType.Box, Width: 50, Height: 520)),
            new(
                Position: new Vector2(55, 535),
                Tag: "player",
                Sprite: new("impulse-bird", 90, 90, ZIndex: 5),
                PhysicsBody: new(PhysicsBodyType.Dynamic, Mass: 3, LinearDamping: 0.01f, GravityScale: 1),
                PhysicsShape: new(PhysicsShapeType.Circle, Radius: 45),
                PhysicsMaterial: new(Friction: 0.5f, Restitution: 0.6f))
        };

        // C++: a 50px-wide stack of 4 boxes on the floor.
        for (var i = 1; i <= 4; i++)
        {
            var mass = 10f / i;
            entities.Add(WoodBox(
                new Vector2(575, 625 - i * 55 - 25),
                mass,
                zIndex: 5));
        }

        // C++: the two 50x150 supports and 250x25 top plank.
        entities.Add(WoodPlank(
            "impulse-wood-plank-solid",
            new Vector2(635, 450),
            50,
            150,
            mass: 5));
        entities.Add(WoodPlank(
            "impulse-wood-plank-solid",
            new Vector2(815, 450),
            50,
            150,
            mass: 5));
        entities.Add(WoodPlank(
            "impulse-wood-plank-cracked",
            new Vector2(615, 412),
            250,
            25,
            mass: 2));

        // C++: triangle resting above the top plank.
        entities.Add(new(
            Position: new Vector2(710, 345),
            Sprite: new("impulse-wood-triangle", 60, 60, ZIndex: 5),
            PhysicsBody: new(PhysicsBodyType.Dynamic, Mass: 0.5f),
            PhysicsShape: new(
                PhysicsShapeType.Polygon,
                Vertices: new[] { new Vector2(30, 30), new Vector2(-30, 30), new Vector2(0, -30) }),
            PhysicsMaterial: new(Friction: 0.8f, Restitution: 0.1f)));

        // C++: 5-row pyramid of wood boxes to the right of the structure.
        for (var col = 0; col < 5; col++)
        {
            for (var row = 0; row < col; row++)
            {
                var x = 940f + col * 50f - row * 25f;
                var y = 550f - row * 52f;
                var mass = 5f / (row + 1f);
                entities.Add(WoodBox(new Vector2(x, y), mass, zIndex: 5));
            }
        }

        // C++: pigs supported by the structure/floor.
        entities.Add(Pig("impulse-pig-1", new Vector2(710, 595), 30, 3));
        entities.Add(Pig("impulse-pig-2", new Vector2(1135, 595), 30, 3));
        entities.Add(Pig("impulse-pig-1", new Vector2(1195, 595), 30, 3));
        entities.Add(Pig("impulse-pig-2", new Vector2(190, 100), 30, 1));

        return new(
            Name: "Impulse Playground",
            MapWidth: 1280,
            MapHeight: 720,
            Physics: new LevelPhysicsDefinition(GravityY: 980),
            Assets:
            [
                new("texture", "impulse-background", "./physicEngineCpp/2DphysicEngineFinal/2DphysicEngineImpulse/assets/angrybirds/background.png"),
                new("texture", "impulse-bird", "./physicEngineCpp/2DphysicEngineFinal/2DphysicEngineImpulse/assets/angrybirds/bird-red.png"),
                new("texture", "impulse-wood-box", "./physicEngineCpp/2DphysicEngineFinal/2DphysicEngineImpulse/assets/angrybirds/wood-box.png"),
                new("texture", "impulse-wood-plank-solid", "./physicEngineCpp/2DphysicEngineFinal/2DphysicEngineImpulse/assets/angrybirds/wood-plank-solid.png"),
                new("texture", "impulse-wood-plank-cracked", "./physicEngineCpp/2DphysicEngineFinal/2DphysicEngineImpulse/assets/angrybirds/wood-plank-cracked.png"),
                new("texture", "impulse-wood-triangle", "./physicEngineCpp/2DphysicEngineFinal/2DphysicEngineImpulse/assets/angrybirds/wood-triangle.png"),
                new("texture", "impulse-pig-1", "./physicEngineCpp/2DphysicEngineFinal/2DphysicEngineImpulse/assets/angrybirds/pig-1.png"),
                new("texture", "impulse-pig-2", "./physicEngineCpp/2DphysicEngineFinal/2DphysicEngineImpulse/assets/angrybirds/pig-2.png")
            ],
            Entities: entities);
    }

    private static LevelEntityDefinition WoodBox(Vector2 position, float mass, int zIndex)
    {
        return new(
            Position: position,
            Sprite: new("impulse-wood-box", 50, 50, ZIndex: zIndex),
            PhysicsBody: new(PhysicsBodyType.Dynamic, Mass: mass, LinearDamping: 0.02f),
            PhysicsShape: new(PhysicsShapeType.Box, Width: 50, Height: 50),
            PhysicsMaterial: new(Friction: 0.9f, Restitution: 0.1f));
    }

    private static LevelEntityDefinition WoodPlank(
        string texture,
        Vector2 position,
        float width,
        float height,
        float mass)
    {
        return new(
            Position: position,
            Sprite: new(texture, (int)width, (int)height, ZIndex: 5),
            PhysicsBody: new(PhysicsBodyType.Dynamic, Mass: mass),
            PhysicsShape: new(PhysicsShapeType.Box, Width: width, Height: height),
            PhysicsMaterial: new(Friction: 0.8f, Restitution: 0.1f));
    }

    private static LevelEntityDefinition Pig(string texture, Vector2 position, float radius, float mass)
    {
        return new(
            Position: position,
            Sprite: new(texture, (int)(radius * 2), (int)(radius * 2), ZIndex: 5),
            PhysicsBody: new(PhysicsBodyType.Dynamic, Mass: mass),
            PhysicsShape: new(PhysicsShapeType.Circle, Radius: radius),
            PhysicsMaterial: new(Friction: 0.6f, Restitution: 0.2f));
    }
}
