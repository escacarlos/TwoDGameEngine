using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using nkast.Aether.Physics2D.Dynamics;

namespace TwoDGameEngine.MonoGame;

public sealed class Level4Game : Game
{
    private const float PixelsPerMeter = 50f;
    private const int ScreenWidth = 1280;
    private const int ScreenHeight = 720;

    private readonly GraphicsDeviceManager graphics;
    private SpriteBatch spriteBatch = null!;
    private Texture2D pixel = null!;
    private World world = null!;
    private readonly Dictionary<Body, Level4Visual> visuals = new();
    private Body mouseBody = null!;
    private MouseState previousMouse;

    public Level4Game()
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

        world = new World { Gravity = new Vector2(0, -9.82f) };
        CreateWalls();

        CreateStaticCircle(new Vector2(-4.5f, 0), 1.8f, Color.DarkSlateGray);
        CreateStaticCircle(new Vector2(3.5f, 1.5f), 2.5f, Color.DarkSlateGray);

        mouseBody = CreateDynamicCircle(new Vector2(-7f, 3f), 0.55f, Color.Yellow);
        CreateDynamicBox(new Vector2(-2f, 2f), 1.8f, 0.9f, Color.CornflowerBlue, new Vector2(1.5f, 0));
        CreateDynamicCircle(new Vector2(-1f, 4f), 0.65f, Color.Orange);
        CreateDynamicCircle(new Vector2(1f, 3f), 0.45f, Color.OrangeRed);
        CreateDynamicBox(new Vector2(5f, 3f), 1.2f, 1.2f, Color.MediumPurple, new Vector2(-1f, 0));
    }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        if (keyboard.IsKeyDown(Keys.Escape))
            Exit();

        var mouse = Mouse.GetState();
        var mouseWorld = ScreenToWorld(new Vector2(mouse.X, mouse.Y));
        mouseBody.Position = mouseWorld;
        mouseBody.LinearVelocity = Vector2.Zero;

        if (mouse.LeftButton == ButtonState.Pressed && previousMouse.LeftButton == ButtonState.Released)
            CreateDynamicCircle(mouseWorld, 0.75f, Color.LimeGreen);

        foreach (var visual in visuals)
        {
            if (visual.Value.IsDynamic)
                visual.Key.ApplyTorque(8f);
        }

        world.Step((float)Math.Min(gameTime.ElapsedGameTime.TotalSeconds, 1f / 30f));
        previousMouse = mouse;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(15, 7, 33));
        spriteBatch.Begin(samplerState: SamplerState.PointClamp);

        foreach (var (body, visual) in visuals)
        {
            var screenPosition = WorldToScreen(body.Position);
            if (visual.Shape == Level4Shape.Circle)
                DrawCircle(screenPosition, visual.Width * PixelsPerMeter / 2, visual.Color);
            else
                DrawBox(screenPosition, visual.Width * PixelsPerMeter, visual.Height * PixelsPerMeter, -body.Rotation, visual.Color);
        }

        spriteBatch.End();
        base.Draw(gameTime);
    }

    private void CreateWalls()
    {
        CreateStaticBox(new Vector2(0, -6.95f), 25.6f, 0.5f, Color.Gray);
        CreateStaticBox(new Vector2(0, 6.95f), 25.6f, 0.5f, Color.Gray);
        CreateStaticBox(new Vector2(-12.55f, 0), 0.5f, 14.4f, Color.Gray);
        CreateStaticBox(new Vector2(12.55f, 0), 0.5f, 14.4f, Color.Gray);
    }

    private void CreateStaticBox(Vector2 position, float width, float height, Color color)
    {
        var body = world.CreateBody(position, 0, BodyType.Static);
        var fixture = body.CreateRectangle(width, height, 1f, Vector2.Zero);
        fixture.Friction = 0.8f;
        fixture.Restitution = 0.2f;
        visuals.Add(body, new Level4Visual(Level4Shape.Box, width, height, color, false));
    }

    private void CreateStaticCircle(Vector2 position, float radius, Color color)
    {
        var body = world.CreateBody(position, 0, BodyType.Static);
        var fixture = body.CreateCircle(radius, 1f);
        fixture.Friction = 0.8f;
        fixture.Restitution = 0.2f;
        visuals.Add(body, new Level4Visual(Level4Shape.Circle, radius * 2, radius * 2, color, false));
    }

    private void CreateDynamicBox(Vector2 position, float width, float height, Color color, Vector2 velocity)
    {
        var body = world.CreateBody(position, 0, BodyType.Dynamic);
        body.LinearVelocity = velocity;
        var fixture = body.CreateRectangle(width, height, 1f, Vector2.Zero);
        fixture.Friction = 0.7f;
        fixture.Restitution = 0.3f;
        visuals.Add(body, new Level4Visual(Level4Shape.Box, width, height, color, true));
    }

    private Body CreateDynamicCircle(Vector2 position, float radius, Color color)
    {
        var body = world.CreateBody(position, 0, BodyType.Dynamic);
        var fixture = body.CreateCircle(radius, 1f);
        fixture.Friction = 0.9f;
        fixture.Restitution = 0.5f;
        visuals.Add(body, new Level4Visual(Level4Shape.Circle, radius * 2, radius * 2, color, true));
        return body;
    }

    private static Vector2 ScreenToWorld(Vector2 screen)
    {
        return new Vector2(
            (screen.X - ScreenWidth / 2f) / PixelsPerMeter,
            (ScreenHeight / 2f - screen.Y) / PixelsPerMeter);
    }

    private static Vector2 WorldToScreen(Vector2 world)
    {
        return new Vector2(
            ScreenWidth / 2f + world.X * PixelsPerMeter,
            ScreenHeight / 2f - world.Y * PixelsPerMeter);
    }

    private void DrawBox(Vector2 center, float width, float height, float rotation, Color color)
    {
        spriteBatch.Draw(
            pixel,
            center,
            null,
            color,
            rotation,
            new Vector2(0.5f),
            new Vector2(width, height),
            SpriteEffects.None,
            0);

        DrawRectangleOutline(center, width, height, rotation, Color.White);
    }

    private void DrawRectangleOutline(Vector2 center, float width, float height, float rotation, Color color)
    {
        var halfWidth = width / 2;
        var halfHeight = height / 2;
        var corners = new[]
        {
            RotatePoint(new Vector2(-halfWidth, -halfHeight), rotation) + center,
            RotatePoint(new Vector2(halfWidth, -halfHeight), rotation) + center,
            RotatePoint(new Vector2(halfWidth, halfHeight), rotation) + center,
            RotatePoint(new Vector2(-halfWidth, halfHeight), rotation) + center
        };

        for (var i = 0; i < corners.Length; i++)
            DrawLine(corners[i], corners[(i + 1) % corners.Length], color, 2);
    }

    private void DrawCircle(Vector2 center, float radius, Color color)
    {
        for (var y = -radius; y <= radius; y++)
        {
            var halfWidth = MathF.Sqrt(MathF.Max(0, radius * radius - y * y));
            spriteBatch.Draw(pixel,
                new Rectangle((int)MathF.Round(center.X - halfWidth), (int)MathF.Round(center.Y + y), (int)MathF.Round(halfWidth * 2), 1),
                color);
        }
        const int segments = 32;
        var previous = center + new Vector2(radius, 0);
        for (var i = 1; i <= segments; i++)
        {
            var angle = i * MathF.PI * 2 / segments;
            var next = center + new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
            DrawLine(previous, next, Color.White, 2);
            previous = next;
        }
    }

    private void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
    {
        var delta = end - start;
        spriteBatch.Draw(
            pixel,
            start,
            null,
            color,
            MathF.Atan2(delta.Y, delta.X),
            Vector2.Zero,
            new Vector2(delta.Length(), thickness),
            SpriteEffects.None,
            0);
    }

    private static Vector2 RotatePoint(Vector2 point, float rotation)
    {
        var cosine = MathF.Cos(rotation);
        var sine = MathF.Sin(rotation);
        return new Vector2(point.X * cosine - point.Y * sine, point.X * sine + point.Y * cosine);
    }

    private enum Level4Shape
    {
        Box,
        Circle
    }

    private readonly record struct Level4Visual(Level4Shape Shape, float Width, float Height, Color Color, bool IsDynamic);
}
