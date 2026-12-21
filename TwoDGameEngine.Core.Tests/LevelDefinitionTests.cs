using System.Numerics;
using System.Text.Json;
using TwoDGameEngine.Core;

namespace _TwoDGameEngine.Core.Tests;

public sealed class LevelDefinitionTests
{
    [Fact]
    public void LevelFactoryMaterializesEntitiesAndComponents()
    {
        var level = new LevelDefinition(
            "Test",
            1280,
            720,
            [],
            [
                new(
                    new Vector2(10, 20),
                    Tag: "player",
                    Sprite: new("bird", 60, 60),
                    PhysicsBody: new(PhysicsBodyType.Dynamic, Mass: 3),
                    PhysicsShape: new(PhysicsShapeType.Circle, Radius: 30),
                    PhysicsMaterial: new(Friction: 0.5f, Restitution: 0.6f))
            ]);
        var registry = new Registry();

        var loaded = new LevelFactory().Load(registry, level);
        var entity = Assert.Single(registry.Entities);

        Assert.Equal("Test", loaded.Name);
        Assert.Equal(new Vector2(10, 20), registry.GetComponent<TransformComponent>(entity).Position);
        Assert.True(registry.HasTag(entity, "player"));
        Assert.Equal("bird", registry.GetComponent<SpriteComponent>(entity).AssetId);
        Assert.Equal(PhysicsBodyType.Dynamic, registry.GetComponent<PhysicsBodyComponent>(entity).BodyType);
        Assert.Equal(PhysicsShapeType.Circle, registry.GetComponent<PhysicsShapeComponent>(entity).ShapeType);
    }

    [Fact]
    public void JsonExporterProducesReadableImportableDocument()
    {
        var level = new LevelDefinition(
            "Export Test",
            640,
            360,
            [new("texture", "bird", "./bird.png")],
            [
                new(
                    new Vector2(100, 120),
                    Tag: "player",
                    Sprite: new("bird", 32, 32),
                    PhysicsBody: new(PhysicsBodyType.Dynamic, Mass: 1),
                    PhysicsShape: new(PhysicsShapeType.Circle, Radius: 16))
            ],
            new LevelPhysicsDefinition(980));

        var json = new LevelJsonExporter().Export(level);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("Export Test", root.GetProperty("name").GetString());
        Assert.Equal(640, root.GetProperty("map_width").GetInt32());
        Assert.Equal(980, root.GetProperty("physics").GetProperty("gravity_y").GetInt32());
        Assert.Equal("bird", root.GetProperty("entities")[0].GetProperty("components").GetProperty("sprite").GetProperty("texture_asset_id").GetString());

        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            var imported = new LevelLoader().Load(new Registry(), path);
            Assert.Equal("Export Test", imported.Name);
            Assert.Equal(640, imported.MapWidth);
            Assert.Equal(360, imported.MapHeight);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
