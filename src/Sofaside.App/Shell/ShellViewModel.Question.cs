using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sofaside.App.Shell;

/// <summary>A question that lies over the page.</summary>
internal sealed partial class ShellViewModel
{
    [ObservableProperty]
    public partial Question? Question { get; private set; }

    public void Ask(Question question) => Question = question;

    [RelayCommand]
    private void SayYes()
    {
        var question = Question;
        Question = null;
        question?.Act();
    }

    [RelayCommand]
    private void SayNo() => Question = null;
}
