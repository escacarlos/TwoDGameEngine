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
                    RigidBody: new(Vector2.Zero))
            ]);
        var registry = new Registry();

        var loaded = new LevelFactory().Load(registry, level);
        var entity = Assert.Single(registry.Entities);

        Assert.Equal("Test", loaded.Name);
        Assert.Equal(new Vector2(10, 20), registry.GetComponent<TransformComponent>(entity).Position);
        Assert.True(registry.HasTag(entity, "player"));
        Assert.Equal("bird", registry.GetComponent<SpriteComponent>(entity).AssetId);
        Assert.Equal(Vector2.Zero, registry.GetComponent<RigidBodyComponent>(entity).Velocity);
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
                    RigidBody: new(Vector2.Zero))
            ]);

        var json = new LevelJsonExporter().Export(level);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("Export Test", root.GetProperty("name").GetString());
        Assert.Equal(640, root.GetProperty("map_width").GetInt32());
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
