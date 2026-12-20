using System.Windows;
using System.Windows.Input;

namespace VexoraExplorer.Views;

public partial class InputWindow : Window
{
    private readonly Func<string, string?>? _validator;

    public string? InputText { get; private set; }

    public InputWindow(string title, string message, string initialText, string confirmText, Func<string, string?>? validator)
    {
        InitializeComponent();
        _validator = validator;
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
        InputBox.Text = initialText;
        Loaded += (_, _) =>
        {
            InputBox.Focus();
            InputBox.SelectAll();
        };
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch (InvalidOperationException) { }
        }
    }

    private void InputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            TryConfirm();
        }
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => TryConfirm();

    private void TryConfirm()
    {
        var text = InputBox.Text.Trim();
        var error = _validator?.Invoke(text);
        if (!string.IsNullOrEmpty(error))
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            InputBox.Focus();
            InputBox.SelectAll();
            return;
        }
        InputText = text;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        InputText = null;
        Close();
    }
}
