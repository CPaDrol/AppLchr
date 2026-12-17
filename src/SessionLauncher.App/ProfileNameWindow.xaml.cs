using System.Windows;

namespace SessionLauncher.App;

public partial class ProfileNameWindow : Window
{
    public ProfileNameWindow(string title, string initialName)
    {
        InitializeComponent();
        Title = title;
        LblTitle.Text = title;
        TxtName.Text = initialName;
        Loaded += (_, _) =>
        {
            TxtName.Focus();
            TxtName.SelectAll();
        };
    }

    public string ProfileName => TxtName.Text.Trim();

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtName.Text))
        {
            MessageBox.Show(this, "Le nom du profil est obligatoire.", "Session Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
    }
}
