namespace StreamInstall.App.Services;

/// <summary>Lets the view model ask for a folder without knowing about WPF dialogs.</summary>
public interface IFolderPicker
{
    string? PickFolder(string title, string? initialDirectory);
}
