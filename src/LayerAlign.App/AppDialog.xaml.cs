using System.Windows;
using System.Windows.Input;

namespace LayerAlign.App;

internal enum SaveDecision { Cancel, Save, Discard }

public partial class AppDialog : Window
{
    internal SaveDecision Decision { get; private set; } = SaveDecision.Cancel;

    internal AppDialog(Window? owner, string title, string message, bool confirmation)
    {
        InitializeComponent();
        if (owner is not null) Owner = owner;
        Title = title;
        MessageText.Text = message;
        MaxHeight = Math.Max(240, SystemParameters.WorkArea.Height - 64);
        MessageScroll.MaxHeight = Math.Max(100, MaxHeight - 160);
        if (confirmation)
        {
            Width = 500;
            SaveAction.IsDefault = true;
        }
        else
        {
            SaveAction.Visibility = Visibility.Collapsed;
            DiscardAction.Visibility = Visibility.Collapsed;
            CancelAction.Content = "Закрыть";
            CancelAction.IsDefault = true;
            if (message.Length > 500)
            {
                Height = Math.Min(680, MaxHeight);
                SizeToContent = SizeToContent.Manual;
            }
        }
    }

    internal static SaveDecision Confirm(Window owner)
    {
        var dialog = new AppDialog(owner, "Несохранённые изменения",
            "Сохранить изменения текущего проекта перед продолжением?", true);
        dialog.ShowDialog();
        return dialog.Decision;
    }

    internal static void ShowMessage(Window owner, string title, string message) =>
        new AppDialog(owner, title, message, false).ShowDialog();

    private void ChooseSave(object sender, RoutedEventArgs e)
    {
        Decision = SaveDecision.Save;
        DialogResult = true;
    }

    private void ChooseDiscard(object sender, RoutedEventArgs e)
    {
        Decision = SaveDecision.Discard;
        DialogResult = true;
    }

    private void CloseDialog(object sender, RoutedEventArgs e) => Close();

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }
}
