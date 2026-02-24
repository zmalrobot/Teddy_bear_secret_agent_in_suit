using System.IO;
using System.Windows.Forms;

namespace KillTheBrainrot.LevelEditor.Services;

public static class FilePicker
{
    public static bool TryPickPng(string? initialDirectory, string title, string filter, out string? selectedPath)
    {
        using var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = filter,
            CheckFileExists = true,
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        var result = dialog.ShowDialog();
        if (result == DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.FileName))
        {
            selectedPath = dialog.FileName;
            return true;
        }

        selectedPath = null;
        return false;
    }
}
