namespace ASCIIStudio.UI.Services;

/// <summary>
/// Implemented by module ViewModels to handle Ctrl+Z/Y/S/O/C/V shortcuts cleanly.
/// </summary>
public interface IHotkeyHandler
{
    void OnUndo() { }
    void OnRedo() { }
    void OnSave() { }
    void OnOpen() { }
    void OnCopy() { }
    void OnPaste() { }
}
