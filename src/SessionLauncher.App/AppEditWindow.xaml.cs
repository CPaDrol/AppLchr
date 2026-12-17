using System;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using SessionLauncher.Core;

namespace SessionLauncher.App;

public partial class AppEditWindow : Window
{
    private readonly AppEntry _app;

    public AppEditWindow(AppEntry app)
    {
        InitializeComponent();
        _app = app;

        TxtName.Text = app.Name;
        TxtPath.Text = app.ExecutablePath;
        TxtArguments.Text = app.Arguments;
        TxtWorkingDirectory.Text = app.WorkingDirectory;
        ChkEnabled.IsChecked = app.Enabled;
        ChkWatch.IsChecked = app.WatchChildren;
        ChkBackground.IsChecked = app.LaunchInBackground;
    }

    private void BtnBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choisir l'exécutable",
            Filter = "Exécutables (*.exe;*.bat;*.cmd;*.lnk)|*.exe;*.bat;*.cmd;*.lnk|Tous les fichiers (*.*)|*.*",
            CheckFileExists = true,
        };

        if (!string.IsNullOrWhiteSpace(TxtPath.Text))
        {
            try
            {
                var directory = Path.GetDirectoryName(TxtPath.Text);
                if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                {
                    dialog.InitialDirectory = directory;
                }
            }
            catch (ArgumentException)
            {
            }
        }

        if (dialog.ShowDialog(this) == true)
        {
            TxtPath.Text = dialog.FileName;
            if (string.IsNullOrWhiteSpace(TxtName.Text) || TxtName.Text == "Nouvelle application")
            {
                TxtName.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
            }
        }
    }

    private void BtnBrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choisir le dossier de travail",
        };

        if (dialog.ShowDialog(this) == true)
        {
            TxtWorkingDirectory.Text = dialog.FolderName;
        }
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtName.Text))
        {
            MessageBox.Show(this, "Le nom est obligatoire.", "Session Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(TxtPath.Text))
        {
            MessageBox.Show(this, "Le chemin de l'exécutable est obligatoire.", "Session Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _app.Name = TxtName.Text.Trim();
        _app.ExecutablePath = TxtPath.Text.Trim();
        _app.Arguments = TxtArguments.Text.Trim();
        _app.WorkingDirectory = TxtWorkingDirectory.Text.Trim();
        _app.Enabled = ChkEnabled.IsChecked == true;
        _app.WatchChildren = ChkWatch.IsChecked == true;
        _app.LaunchInBackground = ChkBackground.IsChecked == true;

        DialogResult = true;
    }
}
