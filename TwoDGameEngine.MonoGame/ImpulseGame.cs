using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using nkast.Aether.Physics2D.Dynamics;
using nkast.Aether.Physics2D.Dynamics.Joints;

namespace TwoDGameEngine.MonoGame;

public sealed class ImpulseGame : Game
{
    private const float PixelsPerMeter = 50f;
    private const int ScreenWidth = 1280;
    private const int ScreenHeight = 720;

    private readonly GraphicsDeviceManager graphics;
    private SpriteBatch spriteBatch = null!;
    private Texture2D pixel = null!;
    private Texture2D background = null!;
    private readonly Dictionary<string, Texture2D> textures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Body, ImpulseVisual> visuals = new();
    private readonly List<Body> bodies = new();
    private World world = null!;
    private Body bird = null!;
    private KeyboardState previousKeyboard;
    private MouseState previousMouse;

    public ImpulseGame()
    {
        graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        graphics.PreferredBackBufferWidth = ScreenWidth;
        graphics.PreferredBackBufferHeight = ScreenHeight;
        graphics.ApplyChanges();
        base.Initialize();
    }

    protected override void LoadContent()
    {
        spriteBatch = new SpriteBatch(GraphicsDevice);
        pixel = new Texture2D(GraphicsDevice, 1, 1);
        pixel.SetData(new[] { Color.White });

        background = LoadTexture("background.png");
        LoadTexture("bird-red.png");
        LoadTexture("pig-1.png");
        LoadTexture("pig-2.png");
        LoadTexture("rock-box.png");
        LoadTexture("rock-bridge-anchor.png");
        LoadTexture("rock-round.png");
        LoadTexture("wood-box.png");
        LoadTexture("wood-bridge-step.png");
        LoadTexture("wood-plank-cracked.png");
        LoadTexture("wood-plank-solid.png");
        LoadTexture("wood-triangle.png");

        world = new World { Gravity = new Vector2(0, -9.82f) };
        CreateEnvironment();
        CreateBird();
        CreateBoxStack();
        CreateStructure();
        CreatePyramid();
        CreateBridge();
        CreatePigs();
    }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        if (keyboard.IsKeyDown(Keys.Escape))
            Exit();
        if (keyboard.IsKeyDown(Keys.Up) && previousKeyboard.IsKeyUp(Keys.Up))
            bird.ApplyLinearImpulse(new Vector2(0, 6f));
        if (keyboard.IsKeyDown(Keys.Left) && previousKeyboard.IsKeyUp(Keys.Left))
            bird.ApplyLinearImpulse(new Vector2(-8f, 0));
        if (keyboard.IsKeyDown(Keys.Right) && previousKeyboard.IsKeyUp(Keys.Right))
            bird.ApplyLinearImpulse(new Vector2(8f, 0));

        var mouse = Mouse.GetState();
        if (mouse.LeftButton == ButtonState.Pressed && previousMouse.LeftButton == ButtonState.Released)
        {
            var position = ScreenToWorld(new Vector2(mouse.X, mouse.Y));
            CreateBox(position, 1.2f, 1.2f, 1f, "rock-box.png");
        }
        if (mouse.RightButton == ButtonState.Pressed && previousMouse.RightButton == ButtonState.Released)
        {
            var position = ScreenToWorld(new Vector2(mouse.X, mouse.Y));
            CreateCircle(position, 1.2f, 1f, "rock-round.png");
        }

        world.Step((float)Math.Min(gameTime.ElapsedGameTime.TotalSeconds, 1f / 30f));
        previousKeyboard = keyboard;
        previousMouse = mouse;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);
        spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        spriteBatch.Draw(background, new Rectangle(0, 0, ScreenWidth, ScreenHeight), Color.White);

        foreach (var (body, visual) in visuals)
        {
            var position = WorldToScreen(body.Position);
            if (visual.Texture is null)
            {
                spriteBatch.Draw(
                    pixel,
                    position,
                    null,
                    visual.Color,
                    -body.Rotation,
                    new Vector2(0.5f),
                    new Vector2(visual.WidthPixels, visual.HeightPixels),
                    SpriteEffects.None,
                    0);
            }
            else
            {
                spriteBatch.Draw(
                    visual.Texture,
                    position,
                    null,
                    Color.White,
                    -body.Rotation,
                    new Vector2(visual.Texture.Width / 2f, visual.Texture.Height / 2f),
                    new Vector2(
                        visual.WidthPixels / visual.Texture.Width,
                        visual.HeightPixels / visual.Texture.Height),
                    SpriteEffects.None,
                    0);
            }
        }

        spriteBatch.End();
        base.Draw(gameTime);
    }

    private void CreateEnvironment()
    {
        CreateStaticBox(CppToWorld(615, 650), 1230f / PixelsPerMeter, 50f / PixelsPerMeter, "gray", null);
        CreateStaticBox(CppToWorld(25, 325), 50f / PixelsPerMeter, 520f / PixelsPerMeter, "gray", null);
        CreateStaticBox(CppToWorld(1255, 325), 50f / PixelsPerMeter, 520f / PixelsPerMeter, "gray", null);
    }

    private void CreateBird()
    {
        bird = CreateCircle(CppToWorld(100, 580), 1.8f, 3f, "bird-red.png");
    }

    private void CreateBoxStack()
    {
        for (var i = 1; i <= 4; i++)
        {
            var mass = 10f / i;
            CreateBox(CppToWorld(600, 650 - i * 55), 1f, 1f, mass, "wood-box.png");
        }
    }

    private void CreateStructure()
    {
        CreateBox(CppToWorld(660, 550), 1f, 3f, 5f, "wood-plank-solid.png");
        CreateBox(CppToWorld(820, 550), 1f, 3f, 5f, "wood-plank-solid.png");
        CreateBox(CppToWorld(740, 450), 5f, 0.5f, 2f, "wood-plank-cracked.png");
        CreateBox(CppToWorld(740, 400), 1.2f, 1.2f, 0.5f, "wood-triangle.png");
    }

    private void CreatePyramid()
    {
        for (var col = 0; col < 5; col++)
        {
            for (var row = 0; row < col; row++)
            {
                var x = 940f + col * 50f - row * 25f;
                var y = 600f - row * 52f;
                var mass = 5f / (row + 1f);
                CreateBox(CppToWorld(x, y), 1f, 1f, mass, "wood-box.png");
            }
        }
    }

    private void CreateBridge()
    {
        var floor = GetStaticBodyAt(CppToWorld(615, 650));
        CreateStaticBox(CppToWorld(200, 200), 1.6f, 0.4f, "rock", "rock-bridge-anchor.png");
        var startAnchor = GetStaticBodyAt(CppToWorld(200, 200));
        var previous = floor;

        for (var i = 1; i <= 10; i++)
        {
            var x = 230f + i * 33f;
            var y = 220f;
            var mass = i == 10 ? 0f : 3f;
            var step = mass == 0
                ? CreateStaticCircle(CppToWorld(x, y), 0.3f, "wood-bridge-step.png")
                : CreateCircle(CppToWorld(x, y), 0.6f, mass, "wood-bridge-step.png");

            AddRevoluteJoint(previous, step, CppToWorld(x, y));
            previous = step;
        }

        var endCppX = previous.Position.X * PixelsPerMeter + ScreenWidth / 2f + 60f;
        var endCppY = ScreenHeight / 2f - previous.Position.Y * PixelsPerMeter - 20f;
        CreateStaticBox(CppToWorld(endCppX, endCppY),
            1.6f, 0.4f, "rock", "rock-bridge-anchor.png");
        if (previous is not null)
            _ = startAnchor;
    }

    private void CreatePigs()
    {
        CreateCircle(CppToWorld(740, 600), 1.2f, 3f, "pig-1.png");
        CreateCircle(CppToWorld(1220, 600), 1.2f, 3f, "pig-2.png");
        CreateCircle(CppToWorld(1280, 600), 1.2f, 3f, "pig-1.png");
        CreateCircle(CppToWorld(220, 130), 1.2f, 1f, "pig-2.png");
    }

    private Body CreateStaticBox(Vector2 position, float width, float height, string colorName, string? textureName)
    {
        var body = world.CreateBody(position, 0, BodyType.Static);
        var fixture = body.CreateRectangle(width, height, 1f, Vector2.Zero);
        fixture.Friction = 0.8f;
        fixture.Restitution = 0.1f;
        RegisterVisual(body, width * PixelsPerMeter, height * PixelsPerMeter, textureName, colorName);
        bodies.Add(body);
        return body;
    }

    private void CreateStaticBox(Vector2 position, float width, float height, string textureName)
    {
        CreateStaticBox(position, width, height, "gray", textureName);
    }

    private Body CreateBox(Vector2 position, float width, float height, float mass, string textureName)
    {
        var body = world.CreateBody(position, 0, mass > 0 ? BodyType.Dynamic : BodyType.Static);
        var fixture = body.CreateRectangle(width, height, mass > 0 ? mass / (width * height) : 1f, Vector2.Zero);
        fixture.Friction = 0.9f;
        fixture.Restitution = textureName == "wood-plank-cracked.png" ? 0 : 0.1f;
        RegisterVisual(body, width * PixelsPerMeter, height * PixelsPerMeter, textureName, "gray");
        bodies.Add(body);
        return body;
    }

    private Body CreateCircle(Vector2 position, float diameterMeters, float mass, string textureName)
    {
        var radius = diameterMeters / 2f;
        var body = world.CreateBody(position, 0, mass > 0 ? BodyType.Dynamic : BodyType.Static);
        var fixture = body.CreateCircle(radius, mass > 0 ? mass : 1f);
        fixture.Friction = textureName == "rock-round.png" ? 0.4f : 0.6f;
        fixture.Restitution = textureName == "bird-red.png" ? 0.6f : 0.2f;
        RegisterVisual(body, diameterMeters * PixelsPerMeter, diameterMeters * PixelsPerMeter, textureName, "gray");
        bodies.Add(body);
        return body;
    }

    private Body CreateStaticCircle(Vector2 position, float radius, string textureName)
    {
        var body = world.CreateBody(position, 0, BodyType.Static);
        var fixture = body.CreateCircle(radius, 1f);
        fixture.Friction = 0.8f;
        fixture.Restitution = 0.1f;
        RegisterVisual(body, radius * 2 * PixelsPerMeter, radius * 2 * PixelsPerMeter, textureName, "gray");
        bodies.Add(body);
        return body;
    }

    private void AddRevoluteJoint(Body a, Body b, Vector2 anchor)
    {
        var joint = new RevoluteJoint(a, b, anchor, true);
        world.Add(joint);
    }

    private void RegisterVisual(Body body, float widthPixels, float heightPixels, string? textureName, string colorName)
    {
        Texture2D? texture = null;
        if (textureName is not null)
            textures.TryGetValue(textureName, out texture);
        visuals.Add(body, new ImpulseVisual(
            texture,
            widthPixels,
            heightPixels,
            colorName == "gray" ? Color.Gray : Color.DarkSlateGray));
    }

    private Body GetStaticBodyAt(Vector2 position)
    {
        return bodies.First(body => body.BodyType == BodyType.Static &&
                                   (body.Position - position).LengthSquared() < 0.0001f);
    }

    private Texture2D LoadTexture(string fileName)
    {
        var path = ResolveAssetPath(fileName);
        Texture2D texture;
        if (path is not null)
        {
            using var stream = File.OpenRead(path);
            texture = Texture2D.FromStream(GraphicsDevice, stream);
        }
        else
        {
            texture = CreateFallbackTexture(fileName);
        }
        textures[fileName] = texture;
        if (fileName == "background.png")
            background = texture;
        return texture;
    }

    private static string? ResolveAssetPath(string fileName)
    {
        var relative = $@"assets\images\angrybirds\{fileName}";
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, relative),
            Path.Combine(Directory.GetCurrentDirectory(), relative),
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", relative)
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private Texture2D CreateFallbackTexture(string fileName)
    {
        if (fileName == "background.png")
        {
            var texture = new Texture2D(GraphicsDevice, ScreenWidth, ScreenHeight);
            var pixels = new Color[ScreenWidth * ScreenHeight];
            for (var y = 0; y < ScreenHeight; y++)
            {
                var skyAmount = y < ScreenHeight * 0.75f ? 1f - y / (ScreenHeight * 0.75f) : 0f;
                for (var x = 0; x < ScreenWidth; x++)
                {
                    pixels[y * ScreenWidth + x] = y < ScreenHeight * 0.75f
                        ? new Color(70 + (int)(80 * skyAmount), 150 + (int)(55 * skyAmount), 230)
                        : new Color(90, 150, 55);
                }
            }
            texture.SetData(pixels);
            return texture;
        }

        const int size = 64;
        var sprite = new Texture2D(GraphicsDevice, size, size);
        var spritePixels = new Color[size * size];
        var baseColor = fileName.Contains("pig", StringComparison.OrdinalIgnoreCase)
            ? new Color(120, 190, 80)
            : fileName.Contains("bird", StringComparison.OrdinalIgnoreCase)
                ? new Color(220, 55, 45)
                : fileName.Contains("wood", StringComparison.OrdinalIgnoreCase)
                    ? new Color(150, 95, 45)
                    : new Color(120, 120, 125);

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var dx = (x - 31.5f) / 31.5f;
                var dy = (y - 31.5f) / 31.5f;
                var circular = fileName.Contains("bird", StringComparison.OrdinalIgnoreCase) ||
                               fileName.Contains("pig", StringComparison.OrdinalIgnoreCase) ||
                               fileName.Contains("rock-round", StringComparison.OrdinalIgnoreCase);
                var inside = circular ? dx * dx + dy * dy <= 1f : true;
                spritePixels[y * size + x] = inside ? baseColor : Color.Transparent;
            }
        }
        sprite.SetData(spritePixels);
        return sprite;
    }

    private static Vector2 CppToWorld(Vector2 cpp)
    {
        return new Vector2(
            (cpp.X - ScreenWidth / 2f) / PixelsPerMeter,
            (ScreenHeight / 2f - cpp.Y) / PixelsPerMeter);
    }

    private static Vector2 CppToWorld(float x, float y) => CppToWorld(new Vector2(x, y));

    private static Vector2 WorldToScreen(Vector2 world)
    {
        return new Vector2(
            ScreenWidth / 2f + world.X * PixelsPerMeter,
            ScreenHeight / 2f - world.Y * PixelsPerMeter);
    }

    private static Vector2 ScreenToWorld(Vector2 screen)
    {
        return new Vector2(
            (screen.X - ScreenWidth / 2f) / PixelsPerMeter,
            (ScreenHeight / 2f - screen.Y) / PixelsPerMeter);
    }

    private readonly record struct ImpulseVisual(Texture2D? Texture, float WidthPixels, float HeightPixels, Color Color);
}
