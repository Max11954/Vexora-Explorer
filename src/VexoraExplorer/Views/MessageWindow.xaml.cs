using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace VexoraExplorer.Views;

public partial class MessageWindow : Window
{
    public bool Result { get; private set; }

    public MessageWindow(string title, string message, string confirmText, string? cancelText, bool isDanger, bool isError, bool isInfo)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
        if (string.IsNullOrEmpty(cancelText))
        {
            CancelButton.Visibility = Visibility.Collapsed;
        }
        else
        {
            CancelButton.Content = cancelText;
        }

        if (isDanger)
        {
            ConfirmButton.Style = (Style)FindResource("DangerButtonStyle");
            IconBadge.Background = (Brush)FindResource("DangerSoftBrush");
            IconGlyph.Foreground = (Brush)FindResource("DangerBrush");
            IconGlyph.Text = "\uE74D";
        }
        else if (isError)
        {
            IconBadge.Background = (Brush)FindResource("DangerSoftBrush");
            IconGlyph.Foreground = (Brush)FindResource("DangerBrush");
            IconGlyph.Text = "\uE783";
        }
        else if (isInfo)
        {
            IconBadge.Background = (Brush)FindResource("AccentSoftBrush");
            IconGlyph.Foreground = (Brush)FindResource("AccentBrush");
            IconGlyph.Text = "\uE946";
        }

        Loaded += (_, _) =>
        {
            if (string.IsNullOrEmpty(cancelText)) ConfirmButton.Focus();
            else CancelButton.Focus();
        };
        Closing += (_, _) =>
        {
            if (!Result) Result = false;
        };
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch (InvalidOperationException) { }
        }
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        Result = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        Result = false;
        Close();
    }
}
