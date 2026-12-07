using System.Windows;

namespace Pairadise;

public partial class RenameDialog : Window
{
    public string Result { get; private set; } = "";

    public RenameDialog(string current, string windowsName)
    {
        Pairadise.Services.TitleBar.Apply(this);
        InitializeComponent();
        Hint.Text = $"Windows calls this \"{windowsName}\". Your nickname is stored by Pairadise, so Windows can't reset it.";
        NameBox.Text = current == windowsName ? "" : current;
        Loaded += (_, _) => { NameBox.Focus(); NameBox.SelectAll(); };
    }

    void Save_Click(object sender, RoutedEventArgs e) { Result = NameBox.Text.Trim(); DialogResult = true; }
    void Clear_Click(object sender, RoutedEventArgs e) { Result = ""; DialogResult = true; }
}
