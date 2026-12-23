using Microsoft.Xna.Framework;

namespace TwoDGameEngine.MonoGame;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && string.Equals(args[0], "level4", StringComparison.OrdinalIgnoreCase))
        {
            using var level4 = new Level4Game();
            level4.Run();
            return;
        }
        if (args.Length > 0 && string.Equals(args[0], "chain", StringComparison.OrdinalIgnoreCase))
        {
            using var chain = new ParticleSceneGame(ParticleSceneGame.SceneKind.Chain);
            chain.Run();
            return;
        }
        if (args.Length > 0 && string.Equals(args[0], "softbody", StringComparison.OrdinalIgnoreCase))
        {
            using var softBody = new ParticleSceneGame(ParticleSceneGame.SceneKind.SoftBody);
            softBody.Run();
            return;
        }
        if (args.Length > 0 &&
            (string.Equals(args[0], "impulse", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(args[0], "level5", StringComparison.OrdinalIgnoreCase)))
        {
            using var impulse = new ImpulseGame();
            impulse.Run();
            return;
        }

        using var game = args.Length > 0
            ? CreateGame(args[0])
            : new GameEngine("assets/levels/level2.json");
        game.Run();
    }

    private static GameEngine CreateGame(string level)
    {
        if (string.Equals(level, "level1", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(level, "level1.cs", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(level, "level1partial", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(level, "level1-partial", StringComparison.OrdinalIgnoreCase))
            return new GameEngine(Level1Partial.Create());

        if (string.Equals(level, "level2", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(level, "level2.cs", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(level, "level2partial", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(level, "level2-partial", StringComparison.OrdinalIgnoreCase))
            return new GameEngine(Level2Partial.Create());

        if (level.Replace('\\', '/').EndsWith("level1.json", StringComparison.OrdinalIgnoreCase))
            return new GameEngine(level);
        if (level.Replace('\\', '/').EndsWith("level2.json", StringComparison.OrdinalIgnoreCase))
            return new GameEngine(level);

        return new GameEngine(level);
    }
}
