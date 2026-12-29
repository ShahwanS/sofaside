using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Sofaside.Stores.Manual;

namespace Sofaside.App.Adding;

/// <summary>One possible game. The user can leave it out, rename it or pick another program.</summary>
internal sealed partial class FoundGameViewModel(FolderGame game, Action<FoundGameViewModel> ignore) : ObservableObject
{
    public string Folder => game.Folder;

    public bool IsUnsure => !game.LooksLikeGame;

    [ObservableProperty]
    public partial bool IsChosen { get; set; } = game.LooksLikeGame;

    [ObservableProperty]
    public partial string Name { get; set; } = game.Name;

    [ObservableProperty]
    public partial string Program { get; set; } = game.Program;

    public FolderGame Result => game with
    {
        Name = string.IsNullOrWhiteSpace(Name) ? game.Name : Name.Trim(),
        Program = Program,
    };

    [RelayCommand]
    private void ChangeProgram()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose the program that starts the game",
            Filter = "Programs (*.exe)|*.exe",
            InitialDirectory = Path.GetDirectoryName(Program),
        };
        if (dialog.ShowDialog() == true)
        {
            Program = dialog.FileName;
        }
    }

    [RelayCommand]
    private void Ignore() => ignore(this);
}
