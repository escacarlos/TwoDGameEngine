using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using TwoDGameEngine.Core;
using Vector2 = System.Numerics.Vector2;
using XnaVector2 = Microsoft.Xna.Framework.Vector2;

namespace TwoDGameEngine.MonoGame;

public sealed class GameEngine : Game
{
    private readonly GraphicsDeviceManager graphics;
    private readonly string levelPath;
    private SpriteBatch spriteBatch = null!;
    private readonly Dictionary<string, Texture2D> textures = new(StringComparer.Ordinal);
    private readonly Registry registry = new();
    private Simulation simulation = null!;
    private KeyboardState previousKeyboard;
    private MouseState previousMouse;
    private bool dragActive;
    private Vector2 dragStart;
    private Vector2 cameraPosition;
    private bool debug;
    private LoadedLevel loadedLevel = null!;
    private Texture2D pixel = null!;
    private bool fpsVisible;
    private bool fpsUnlocked;
    private double fpsAccumulator;
    private int fpsFrameCount;
    private double fps;
    private bool controlsVisible;
    private enum TerminalState { None, Win, Lose }
    private TerminalState terminalState;
    private readonly LevelDefinition? levelDefinition;

    public GameEngine(string levelPath)
    {
        this.levelPath = levelPath;
        graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    public GameEngine(LevelDefinition levelDefinition)
    {
        levelPath = levelDefinition.Name;
        this.levelDefinition = levelDefinition;
        graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        graphics.PreferredBackBufferWidth = 1280;
        graphics.PreferredBackBufferHeight = 720;
        graphics.ApplyChanges();
        base.Initialize();
    }

    protected override void LoadContent()
    {
        spriteBatch = new SpriteBatch(GraphicsDevice);
        pixel = new Texture2D(GraphicsDevice, 1, 1);
        pixel.SetData(new[] { Color.White });
        loadedLevel = levelDefinition is null
            ? new LevelLoader().Load(registry, ResolveLevelPath(levelPath))
            : new LevelFactory().Load(registry, levelDefinition);
        simulation = new Simulation(registry)
        {
            MapWidth = loadedLevel.MapWidth,
            MapHeight = loadedLevel.MapHeight,
            WindowWidth = graphics.PreferredBackBufferWidth,
            WindowHeight = graphics.PreferredBackBufferHeight,
            PhysicsGravityY = loadedLevel.PhysicsGravityY
        };
        foreach (var asset in loadedLevel.Assets.Where(asset => asset.Type == "texture"))
        {
            var path = ResolveAssetPath(asset.File);
            using var stream = File.OpenRead(path);
            textures[asset.Id] = Texture2D.FromStream(GraphicsDevice, stream);
        }
    }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        if (keyboard.IsKeyDown(Keys.Escape))
            Exit();
        if (keyboard.IsKeyDown(Keys.F1) && previousKeyboard.IsKeyUp(Keys.F1))
            debug = !debug;
        if (keyboard.IsKeyDown(Keys.F2) && previousKeyboard.IsKeyUp(Keys.F2))
            fpsVisible = !fpsVisible;
        if (keyboard.IsKeyDown(Keys.F3) && previousKeyboard.IsKeyUp(Keys.F3))
        {
            fpsUnlocked = !fpsUnlocked;
            IsFixedTimeStep = !fpsUnlocked;
            graphics.SynchronizeWithVerticalRetrace = !fpsUnlocked;
            graphics.ApplyChanges();
        }
        if ((keyboard.IsKeyDown(Keys.D0) || keyboard.IsKeyDown(Keys.NumPad0)) &&
            (previousKeyboard.IsKeyUp(Keys.D0) && previousKeyboard.IsKeyUp(Keys.NumPad0)))
            controlsVisible = !controlsVisible;

        if (terminalState == TerminalState.None)
        {
            var playerEntities = registry.Entities.Where(entity => registry.HasTag(entity, "player")).ToArray();
            var playerDestroyed = playerEntities.Length == 0 ||
                playerEntities.Any(entity =>
                    registry.TryGetComponent<HealthComponent>(entity, out var health) && health.HealthPercentage <= 0);
            if (playerDestroyed)
                terminalState = TerminalState.Lose;
            else if (simulation.Score >= 10)
                terminalState = TerminalState.Win;
        }

        if (terminalState != TerminalState.None)
        {
            previousKeyboard = keyboard;
            previousMouse = Mouse.GetState();
            base.Update(gameTime);
            return;
        }

        var mouse = Mouse.GetState();
        var mouseWorld = new Vector2(mouse.X, mouse.Y) + cameraPosition;
        if (mouse.LeftButton == ButtonState.Pressed && previousMouse.LeftButton == ButtonState.Released)
        {
            dragActive = true;
            dragStart = mouseWorld;
        }
        if (dragActive && mouse.LeftButton == ButtonState.Released && previousMouse.LeftButton == ButtonState.Pressed)
        {
            ApplyMouseImpulse(dragStart, mouseWorld);
            dragActive = false;
        }

        ApplyPhysicsKeyboardImpulse(keyboard);

        foreach (var entity in registry.Query<KeyboardControlledComponent, RigidBodyComponent>())
        {
            var controls = registry.GetComponent<KeyboardControlledComponent>(entity);
            var body = registry.GetComponent<RigidBodyComponent>(entity);
            var velocity = Vector2.Zero;
            if (keyboard.IsKeyDown(Keys.Up)) velocity += controls.UpVelocity;
            if (keyboard.IsKeyDown(Keys.Right)) velocity += controls.RightVelocity;
            if (keyboard.IsKeyDown(Keys.Down)) velocity += controls.DownVelocity;
            if (keyboard.IsKeyDown(Keys.Left)) velocity += controls.LeftVelocity;
            if (velocity.LengthSquared() > 0)
            {
                var cardinalSpeed = Math.Max(
                    Math.Max(Math.Abs(controls.UpVelocity.Y), Math.Abs(controls.RightVelocity.X)),
                    Math.Max(Math.Abs(controls.DownVelocity.Y), Math.Abs(controls.LeftVelocity.X)));
                velocity = Vector2.Normalize(velocity) * cardinalSpeed;
            }
            body.Velocity = velocity;
            registry.AddComponent(entity, body);
            if (velocity.LengthSquared() > 0)
            {
                var facing = Vector2.Normalize(velocity);
                registry.AddComponent(entity, new FacingComponent { Direction = facing });
                if (registry.TryGetComponent<TransformComponent>(entity, out var transform))
                {
                    if (registry.TryGetComponent<SpriteComponent>(entity, out var sprite))
                    {
                        ApplyFacing(facing, sprite, out var sourceY, out var rotation);
                        sprite.SourceY = sourceY;
                        transform.Rotation = rotation;
                        registry.AddComponent(entity, sprite);
                    }
                    registry.AddComponent(entity, transform);
                }
            }
        }

        if (keyboard.IsKeyDown(Keys.Space) && previousKeyboard.IsKeyUp(Keys.Space))
        {
            foreach (var entity in registry.Entities.Where(entity => registry.HasTag(entity, "player")))
                simulation.SpawnPlayerProjectile(entity);
        }

        simulation.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
        foreach (var entity in registry.Query<CameraFollowComponent, TransformComponent>())
        {
            var transform = registry.GetComponent<TransformComponent>(entity);
            cameraPosition.X = (float)Math.Round(Math.Clamp(transform.Position.X - graphics.PreferredBackBufferWidth / 2f, 0,
                Math.Max(0, loadedLevel.MapWidth - graphics.PreferredBackBufferWidth)));
            cameraPosition.Y = (float)Math.Round(Math.Clamp(transform.Position.Y - graphics.PreferredBackBufferHeight / 2f, 0,
                Math.Max(0, loadedLevel.MapHeight - graphics.PreferredBackBufferHeight)));
        }
        previousKeyboard = keyboard;
        previousMouse = mouse;
        base.Update(gameTime);
    }

    private void ApplyPhysicsKeyboardImpulse(KeyboardState keyboard)
    {
        if (keyboard.IsKeyDown(Keys.Up) && previousKeyboard.IsKeyUp(Keys.Up))
            ApplyPhysicsImpulseToControllable(new Vector2(0, -250));
        if (keyboard.IsKeyDown(Keys.Down) && previousKeyboard.IsKeyUp(Keys.Down))
            ApplyPhysicsImpulseToControllable(new Vector2(0, 250));
        if (keyboard.IsKeyDown(Keys.Left) && previousKeyboard.IsKeyUp(Keys.Left))
            ApplyPhysicsImpulseToControllable(new Vector2(-250, 0));
        if (keyboard.IsKeyDown(Keys.Right) && previousKeyboard.IsKeyUp(Keys.Right))
            ApplyPhysicsImpulseToControllable(new Vector2(250, 0));
    }

    private void ApplyPhysicsImpulseToControllable(Vector2 impulse)
    {
        foreach (var entity in registry.Entities.Where(entity =>
                     registry.HasTag(entity, "physics_controllable") || registry.HasTag(entity, "player")))
        {
            if (!registry.TryGetComponent<PhysicsBodyComponent>(entity, out var body) ||
                body.BodyType != PhysicsBodyType.Dynamic)
                continue;
            body.Velocity += impulse;
            registry.AddComponent(entity, body);
        }
    }

    private void ApplyMouseImpulse(Vector2 dragStartWorld, Vector2 dragEndWorld)
    {
        EntityHandle? nearest = null;
        var nearestDistanceSquared = float.MaxValue;
        foreach (var entity in registry.Query<TransformComponent, PhysicsBodyComponent, PhysicsShapeComponent>())
        {
            var body = registry.GetComponent<PhysicsBodyComponent>(entity);
            if (body.BodyType != PhysicsBodyType.Dynamic)
                continue;
            var transform = registry.GetComponent<TransformComponent>(entity);
            var shape = registry.GetComponent<PhysicsShapeComponent>(entity);
            var center = shape.ShapeType switch
            {
                PhysicsShapeType.Circle => transform.Position + new Vector2(shape.Radius, shape.Radius),
                PhysicsShapeType.Polygon => transform.Position,
                _ => transform.Position + new Vector2(shape.Width / 2, shape.Height / 2)
            };
            var distanceSquared = (center - dragStartWorld).LengthSquared();
            var radius = shape.ShapeType == PhysicsShapeType.Circle
                ? shape.Radius
                : MathF.Max(shape.Width, shape.Height) * 0.75f;
            if (distanceSquared <= radius * radius && distanceSquared < nearestDistanceSquared)
            {
                nearest = entity;
                nearestDistanceSquared = distanceSquared;
            }
        }

        if (!nearest.HasValue)
            return;
        var physicsBody = registry.GetComponent<PhysicsBodyComponent>(nearest.Value);
        physicsBody.Velocity += (dragStartWorld - dragEndWorld) * 4.5f;
        registry.AddComponent(nearest.Value, physicsBody);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(21, 21, 21));
        fpsAccumulator += gameTime.ElapsedGameTime.TotalSeconds;
        fpsFrameCount++;
        if (fpsAccumulator >= 0.25)
        {
            fps = fpsFrameCount / fpsAccumulator;
            fpsAccumulator = 0;
            fpsFrameCount = 0;
        }
        var renderables = new List<(TransformComponent Transform, SpriteComponent Sprite, EntityHandle Entity)>();
        foreach (var entity in registry.Query<TransformComponent, SpriteComponent>())
        {
            var transform = registry.GetComponent<TransformComponent>(entity);
            var sprite = registry.GetComponent<SpriteComponent>(entity);
            var width = sprite.Width * transform.Scale.X;
            var height = sprite.Height * transform.Scale.Y;
            var fixedPosition = sprite.Fixed;
            var position = transform.Position;
            if (!fixedPosition &&
                (position.X + width < cameraPosition.X || position.X > cameraPosition.X + graphics.PreferredBackBufferWidth ||
                 position.Y + height < cameraPosition.Y || position.Y > cameraPosition.Y + graphics.PreferredBackBufferHeight))
                continue;
            renderables.Add((transform, sprite, entity));
        }

        spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        foreach (var item in renderables.OrderBy(item => item.Sprite.ZIndex))
        {
            if (!textures.TryGetValue(item.Sprite.AssetId, out var texture))
                continue;
            var position = item.Transform.Position - (item.Sprite.Fixed ? Vector2.Zero : cameraPosition);
            position = new Vector2((float)Math.Round(position.X), (float)Math.Round(position.Y));
            var source = new Rectangle(item.Sprite.SourceX, item.Sprite.SourceY, item.Sprite.Width, item.Sprite.Height);
            var effects = (item.Sprite.FlipHorizontal ? SpriteEffects.FlipHorizontally : SpriteEffects.None) |
                          (item.Sprite.FlipVertical ? SpriteEffects.FlipVertically : SpriteEffects.None);
            spriteBatch.Draw(texture, position.ToXna(), source, Color.White,
                item.Transform.Rotation * (float)(Math.PI / 180),
                Vector2.Zero.ToXna(), item.Transform.Scale.ToXna(), effects, 0);
        }
        spriteBatch.End();

        spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        foreach (var entity in registry.Query<TransformComponent, HealthComponent>())
        {
            var transform = registry.GetComponent<TransformComponent>(entity);
            var health = registry.GetComponent<HealthComponent>(entity);
            var position = transform.Position - (cameraPosition);
            if (transform.Position.X + 64 < cameraPosition.X || transform.Position.X > cameraPosition.X + graphics.PreferredBackBufferWidth ||
                transform.Position.Y + 64 < cameraPosition.Y || transform.Position.Y > cameraPosition.Y + graphics.PreferredBackBufferHeight)
                continue;
            spriteBatch.Draw(pixel, new Rectangle((int)position.X, (int)position.Y - 8, 32, 4), new Color(255, 0, 0, 180));
            spriteBatch.Draw(pixel, new Rectangle((int)position.X, (int)position.Y - 8,
                (int)(32 * Math.Clamp(health.HealthPercentage, 0, 100) / 100f), 4), new Color(0, 255, 0, 180));
        }
        if (debug)
        {
            foreach (var entity in registry.Query<TransformComponent, BoxColliderComponent>())
            {
                var transform = registry.GetComponent<TransformComponent>(entity);
                var collider = registry.GetComponent<BoxColliderComponent>(entity);
                var position = transform.Position + collider.Offset - cameraPosition;
                spriteBatch.Draw(pixel, new Rectangle((int)position.X, (int)position.Y, collider.Width, 1), Color.Green);
                spriteBatch.Draw(pixel, new Rectangle((int)position.X, (int)(position.Y + collider.Height - 1), collider.Width, 1), Color.Green);
                spriteBatch.Draw(pixel, new Rectangle((int)position.X, (int)position.Y, 1, collider.Height), Color.Green);
                spriteBatch.Draw(pixel, new Rectangle((int)(position.X + collider.Width - 1), (int)position.Y, 1, collider.Height), Color.Green);
            }
        }

        var scoreText = $"SCORE: {simulation.Score}";
        DrawText(scoreText, (graphics.PreferredBackBufferWidth - TextWidth(scoreText, 2)) / 2, 10, 2, Color.White);
        if (fpsVisible)
        {
            var fpsText = $"FPS: {fps:0}";
            DrawText(fpsText, graphics.PreferredBackBufferWidth - TextWidth(fpsText, 2) - 10, 10, 2, Color.Yellow);
        }

        DrawControlsLegend();

        if (terminalState == TerminalState.Win)
        {
            DrawCenteredOverlay("YOU WIN", "GAME OVER", Color.Yellow);
        }
        else if (terminalState == TerminalState.Lose)
        {
            DrawCenteredOverlay("YOU LOSE", "GAME OVER", Color.Red);
        }
        spriteBatch.End();
        base.Draw(gameTime);
    }

    private void DrawControlsLegend()
    {
        if (!controlsVisible)
        {
            const string prompt = "PRESS '0' TO SHOW CONTROLS";
            DrawText(prompt,
                graphics.PreferredBackBufferWidth - TextWidth(prompt, 1) - 12,
                graphics.PreferredBackBufferHeight - 20,
                1,
                Color.White);
            return;
        }

        const string closePrompt = "PRESS '0' TO CLOSE CONTROLS";
        var lines = new[]
        {
            closePrompt,
            "ARROW KEYS - MOVE",
            "SPACE - SHOOT",
            "F1 - COLLIDERS",
            "F2 - FPS",
            "F3 - UNLOCK FPS",
            "ESC - EXIT"
        };
        var lineHeight = 10;
        var startY = graphics.PreferredBackBufferHeight - 12 - lines.Length * lineHeight;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            DrawText(line,
                graphics.PreferredBackBufferWidth - TextWidth(line, 1) - 12,
                startY + i * lineHeight,
                1,
                i == 0 ? Color.Yellow : Color.White);
        }
    }

    private void DrawCenteredOverlay(string title, string subtitle, Color color)
    {
        var titleScale = 5;
        var titleY = graphics.PreferredBackBufferHeight / 2 - 50;
        DrawText(title, (graphics.PreferredBackBufferWidth - TextWidth(title, titleScale)) / 2, titleY, titleScale, color);
        var subtitleScale = 3;
        DrawText(subtitle,
            (graphics.PreferredBackBufferWidth - TextWidth(subtitle, subtitleScale)) / 2,
            titleY + 48,
            subtitleScale,
            color);
    }

    private void DrawText(string text, int x, int y, int scale, Color color)
    {
        var cursorX = x;
        foreach (var character in text.ToUpperInvariant())
        {
            if (character == ' ')
            {
                cursorX += 6 * scale;
                continue;
            }

            if (!GlyphRows.TryGetValue(character, out var rows))
                rows = GlyphRows['?'];

            for (var row = 0; row < rows.Length; row++)
            {
                for (var column = 0; column < 5; column++)
                {
                    if (rows[row][column] == '1')
                    {
                        spriteBatch.Draw(pixel,
                            new Rectangle(cursorX + column * scale, y + row * scale, scale, scale),
                            color);
                    }
                }
            }
            cursorX += 6 * scale;
        }
    }

    private static int TextWidth(string text, int scale) => text.Length * 6 * scale - scale;

    private static readonly IReadOnlyDictionary<char, string[]> GlyphRows = new Dictionary<char, string[]>
    {
        ['0'] = ["11111", "10001", "10011", "10101", "11001", "10001", "11111"],
        ['1'] = ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
        ['2'] = ["11111", "00001", "00001", "11111", "10000", "10000", "11111"],
        ['3'] = ["11111", "00001", "00001", "01111", "00001", "00001", "11111"],
        ['4'] = ["10001", "10001", "10001", "11111", "00001", "00001", "00001"],
        ['5'] = ["11111", "10000", "10000", "11111", "00001", "00001", "11111"],
        ['6'] = ["11111", "10000", "10000", "11111", "10001", "10001", "11111"],
        ['7'] = ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
        ['8'] = ["11111", "10001", "10001", "11111", "10001", "10001", "11111"],
        ['9'] = ["11111", "10001", "10001", "11111", "00001", "00001", "11111"],
        ['A'] = ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
        ['B'] = ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
        ['C'] = ["01111", "10000", "10000", "10000", "10000", "10000", "01111"],
        ['D'] = ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
        ['E'] = ["11111", "10000", "10000", "11111", "10000", "10000", "11111"],
        ['F'] = ["11111", "10000", "10000", "11111", "10000", "10000", "10000"],
        ['G'] = ["01111", "10000", "10000", "10111", "10001", "10001", "01111"],
        ['H'] = ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
        ['I'] = ["11111", "00100", "00100", "00100", "00100", "00100", "11111"],
        ['J'] = ["00111", "00010", "00010", "00010", "10010", "10010", "01100"],
        ['K'] = ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
        ['L'] = ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
        ['M'] = ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
        ['N'] = ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
        ['O'] = ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
        ['P'] = ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
        ['Q'] = ["01110", "10001", "10001", "10001", "10101", "10010", "01101"],
        ['R'] = ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
        ['S'] = ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
        ['T'] = ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
        ['U'] = ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
        ['V'] = ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
        ['W'] = ["10001", "10001", "10001", "10101", "10101", "10101", "01010"],
        ['X'] = ["10001", "10001", "01010", "00100", "01010", "10001", "10001"],
        ['Y'] = ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
        ['Z'] = ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
        ['-'] = ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
        ['\''] = ["00100", "00100", "01000", "00000", "00000", "00000", "00000"],
        ['?'] = ["01110", "10001", "00001", "00010", "00100", "00000", "00100"],
        [':'] = ["00000", "00100", "00100", "00000", "00100", "00100", "00000"]
    };

    private static void ApplyFacing(Vector2 facing, SpriteComponent sprite, out int sourceY, out float rotation)
    {
        var targetAngle = (float)Math.Atan2(facing.Y, facing.X);
        var cardinal = targetAngle switch
        {
            >= -(float)Math.PI * 0.75f and < -(float)Math.PI * 0.25f => (0, -1),
            >= -(float)Math.PI * 0.25f and < (float)Math.PI * 0.25f => (1, 0),
            >= (float)Math.PI * 0.25f and < (float)Math.PI * 0.75f => (0, 1),
            _ => (-1, 0)
        };

        var cardinalIndex = cardinal == (0, -1) ? 0 : cardinal == (1, 0) ? 1 : cardinal == (0, 1) ? 2 : 3;
        sourceY = cardinalIndex * sprite.Height;
        var baseAngle = cardinalIndex switch
        {
            0 => -(float)Math.PI / 2,
            1 => 0,
            2 => (float)Math.PI / 2,
            _ => -(float)Math.PI
        };
        var angleDifference = targetAngle - baseAngle;
        while (angleDifference > (float)Math.PI) angleDifference -= (float)Math.PI * 2;
        while (angleDifference < -(float)Math.PI) angleDifference += (float)Math.PI * 2;
        rotation = angleDifference * (180f / (float)Math.PI);
    }

    private static string ResolveLevelPath(string path)
    {
        if (Path.IsPathRooted(path))
            return path;
        var candidates = new[] { path, Path.Combine(AppContext.BaseDirectory, path), Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", path) };
        return candidates.First(File.Exists);
    }

    private static string ResolveAssetPath(string levelFile)
    {
        var normalized = levelFile.Replace("./", "")
            .Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);
        var outputCandidate = Path.Combine(AppContext.BaseDirectory, normalized);
        if (File.Exists(outputCandidate))
            return outputCandidate;
        var repositoryCandidate = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", normalized));
        return File.Exists(repositoryCandidate) ? repositoryCandidate : outputCandidate;
    }
}

internal static class VectorExtensions
{
    public static XnaVector2 ToXna(this Vector2 vector) =>
        new(vector.X, vector.Y);
}
