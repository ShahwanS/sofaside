using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Sofaside.App.Shell;

/// <summary>Asks before something that can't be undone. The harmless answer has focus.</summary>
public partial class QuestionBox : UserControl
{
    private IInputElement? _before;

    public QuestionBox()
    {
        InitializeComponent();
        IsVisibleChanged += OnVisibleChanged;
    }

    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            _before = Keyboard.FocusedElement;
            Dispatcher.BeginInvoke(No.Focus, DispatcherPriority.Input);
        }
        else
        {
            _before?.Focus();
            _before = null;
        }
    }
}
