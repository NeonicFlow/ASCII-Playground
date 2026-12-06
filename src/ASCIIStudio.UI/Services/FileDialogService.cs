using Microsoft.Win32;

namespace ASCIIStudio.UI.Services;

public interface IFileDialogService
{
    string? OpenFile(string title, string filter);
    string? SaveFile(string title, string filter, string defaultFileName);
}

public sealed class WpfFileDialogService : IFileDialogService
{
    public string? OpenFile(string title, string filter)
    {
        var dlg = new OpenFileDialog
        {
            Title = title,
            Filter = filter
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }

    public string? SaveFile(string title, string filter, string defaultFileName)
    {
        var dlg = new SaveFileDialog
        {
            Title = title,
            Filter = filter,
            FileName = defaultFileName
        };
        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }
}
