using Microsoft.Xna.Framework;

namespace KillTheBrainrot.LevelEditor;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        using var game = new LevelEditorGame();
        game.Run();
    }
}
