using System.Windows.Forms;

namespace KillTheBrainrot.LevelEditor.Services;

public static class FolderPicker
{
    public static bool TryPickContentRoot(string? initialDirectory, out string? selectedPath)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Choose the game's Content folder",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
            dialog.SelectedPath = initialDirectory;

        var result = dialog.ShowDialog();
        if (result == DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            selectedPath = dialog.SelectedPath;
            return true;
        }

        selectedPath = null;
        return false;
    }
}
