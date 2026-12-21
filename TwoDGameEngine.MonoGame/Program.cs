using Microsoft.Xna.Framework;

namespace TwoDGameEngine.MonoGame;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        using var game = args.Length > 0
            ? CreateGame(args[0])
            : new GameEngine("assets/levels/level2.json");
        game.Run();
    }

    private static GameEngine CreateGame(string level)
    {
        if (string.Equals(level, "level3", StringComparison.OrdinalIgnoreCase) ||
            level.Replace('\\', '/').EndsWith("level3.json", StringComparison.OrdinalIgnoreCase))
            return new GameEngine(Level3.Create());
        if (string.Equals(level, "level1partial", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(level, "level1-partial", StringComparison.OrdinalIgnoreCase))
            return new GameEngine(Level1Partial.Create());
        if (string.Equals(level, "level2partial", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(level, "level2-partial", StringComparison.OrdinalIgnoreCase))
            return new GameEngine(Level2Partial.Create());
        return new GameEngine(level);
    }
}
