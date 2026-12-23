using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using nkast.Aether.Physics2D.Dynamics;
using nkast.Aether.Physics2D.Dynamics.Joints;

namespace TwoDGameEngine.MonoGame;

public sealed class ParticleSceneGame : Game
{
    private const float PixelsPerMeter = 50f;
    private const int ScreenWidth = 1280;
    private const int ScreenHeight = 720;

    public enum SceneKind
    {
        Chain,
        SoftBody
    }

    private readonly SceneKind kind;
    private readonly GraphicsDeviceManager graphics;
    private SpriteBatch spriteBatch = null!;
    private Texture2D pixel = null!;
    private World world = null!;
    private readonly List<Body> particles = new();
    private readonly List<(Body A, Body B)> constraints = new();
    private MouseState previousMouse;

    public ParticleSceneGame(SceneKind kind)
    {
        this.kind = kind;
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
        if (kind == SceneKind.Chain)
            CreateChain();
        else
            CreateSoftBody();
    }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        if (keyboard.IsKeyDown(Keys.Escape))
            Exit();

        var push = Vector2.Zero;
        if (keyboard.IsKeyDown(Keys.Left)) push.X -= 20f;
        if (keyboard.IsKeyDown(Keys.Right)) push.X += 20f;
        if (keyboard.IsKeyDown(Keys.Up)) push.Y += 20f;
        if (keyboard.IsKeyDown(Keys.Down)) push.Y -= 20f;

        foreach (var particle in particles)
        {
            if (push != Vector2.Zero)
                particle.ApplyForce(push);
            particle.LinearDamping = 0.8f;
        }

        var mouse = Mouse.GetState();
        if (mouse.LeftButton == ButtonState.Pressed)
        {
            var mouseWorld = ScreenToWorld(new Vector2(mouse.X, mouse.Y));
            var nearest = particles
                .OrderBy(particle => (particle.Position - mouseWorld).LengthSquared())
                .First();
            if ((nearest.Position - mouseWorld).LengthSquared() < 2.25f)
                nearest.ApplyForce((mouseWorld - nearest.Position) * 35f);
        }

        if (mouse.LeftButton == ButtonState.Released && previousMouse.LeftButton == ButtonState.Pressed)
        {
            var mouseWorld = ScreenToWorld(new Vector2(mouse.X, mouse.Y));
            var nearest = particles
                .OrderBy(particle => (particle.Position - mouseWorld).LengthSquared())
                .First();
            if ((nearest.Position - mouseWorld).LengthSquared() < 9f)
                nearest.ApplyLinearImpulse((mouseWorld - nearest.Position) * 2f);
        }

        world.Step((float)Math.Min(gameTime.ElapsedGameTime.TotalSeconds, 1f / 30f));
        previousMouse = mouse;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(15, 7, 33));
        spriteBatch.Begin(samplerState: SamplerState.PointClamp);

        foreach (var (a, b) in constraints)
            DrawLine(WorldToScreen(a.Position), WorldToScreen(b.Position), new Color(100, 180, 255), 2);

        foreach (var particle in particles)
            DrawCircle(WorldToScreen(particle.Position), 6f, kind == SceneKind.Chain ? Color.Cyan : Color.LimeGreen);

        spriteBatch.End();
        base.Draw(gameTime);
    }

    private void CreateWalls()
    {
        CreateStaticBox(new Vector2(0, -6.95f), 25.6f, 0.5f);
        CreateStaticBox(new Vector2(0, 6.95f), 25.6f, 0.5f);
        CreateStaticBox(new Vector2(-12.55f, 0), 0.5f, 14.4f);
        CreateStaticBox(new Vector2(12.55f, 0), 0.5f, 14.4f);
    }

    private void CreateStaticBox(Vector2 position, float width, float height)
    {
        var body = world.CreateBody(position, 0, BodyType.Static);
        var fixture = body.CreateRectangle(width, height, 1f, Vector2.Zero);
        fixture.Friction = 0.8f;
        fixture.Restitution = 0.2f;
    }

    private void CreateChain()
    {
        const int count = 14;
        const float spacing = 0.34f;
        var anchor = world.CreateBody(new Vector2(0, 5.7f), 0, BodyType.Static);

        for (var i = 0; i < count; i++)
        {
            var particle = CreateParticle(new Vector2(0, 5.7f - i * spacing), 0.11f);
            particles.Add(particle);
            if (i == 0)
                AddDistanceConstraint(anchor, particle, anchor.Position, particle.Position, spacing, 4f, 0.9f);
            else
                AddDistanceConstraint(particles[i - 1], particle, particles[i - 1].Position, particle.Position, spacing, 5f, 0.95f);
        }
    }

    private void CreateSoftBody()
    {
        const int columns = 5;
        const int rows = 5;
        const float spacing = 0.55f;

        for (var y = 0; y < rows; y++)
        {
            for (var x = 0; x < columns; x++)
            {
                var particle = CreateParticle(
                    new Vector2((x - (columns - 1) / 2f) * spacing, 3.5f - y * spacing),
                    0.15f);
                particles.Add(particle);
            }
        }

        for (var y = 0; y < rows; y++)
        {
            for (var x = 0; x < columns; x++)
            {
                var index = y * columns + x;
                if (x + 1 < columns)
                    AddDistanceConstraint(particles[index], particles[index + 1], particles[index].Position, particles[index + 1].Position, spacing, 7f, 0.9f);
                if (y + 1 < rows)
                    AddDistanceConstraint(particles[index], particles[index + columns], particles[index].Position, particles[index + columns].Position, spacing, 7f, 0.9f);
                if (x + 1 < columns && y + 1 < rows)
                {
                    var diagonal = spacing * MathF.Sqrt(2);
                    AddDistanceConstraint(particles[index], particles[index + columns + 1], particles[index].Position, particles[index + columns + 1].Position, diagonal, 4f, 0.8f);
                }
                if (x > 0 && y + 1 < rows)
                {
                    var diagonal = spacing * MathF.Sqrt(2);
                    AddDistanceConstraint(particles[index], particles[index + columns - 1], particles[index].Position, particles[index + columns - 1].Position, diagonal, 4f, 0.8f);
                }
            }
        }
    }

    private Body CreateParticle(Vector2 position, float radius)
    {
        var body = world.CreateBody(position, 0, BodyType.Dynamic);
        body.Mass = 1f;
        var fixture = body.CreateCircle(radius, 1f);
        fixture.Friction = 0.7f;
        fixture.Restitution = 0.2f;
        return body;
    }

    private void AddDistanceConstraint(
        Body a,
        Body b,
        Vector2 anchorA,
        Vector2 anchorB,
        float length,
        float frequency,
        float dampingRatio)
    {
        var joint = new DistanceJoint(a, b, anchorA, anchorB, true)
        {
            Length = length,
            Frequency = frequency,
            DampingRatio = dampingRatio
        };
        world.Add(joint);
        constraints.Add((a, b));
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

    private void DrawCircle(Vector2 center, float radius, Color color)
    {
        const int segments = 24;
        var previous = center + new Vector2(radius, 0);
        for (var i = 1; i <= segments; i++)
        {
            var angle = i * MathF.PI * 2 / segments;
            var next = center + new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
            DrawLine(previous, next, Color.White, 1);
            previous = next;
        }
    }

    private void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
    {
        var delta = end - start;
        if (delta.LengthSquared() < 0.0001f)
            return;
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
}
