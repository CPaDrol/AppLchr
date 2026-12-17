using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using SessionLauncher.Core;

namespace SessionLauncher.App;

public partial class MainWindow : Window
{
    private const string DragDataFormat = "application/session-launcher-app";

    private readonly SettingsStore _store = new();
    private readonly WindowsProcessRunner _runner = new();
    private AppSettings _settings = new();
    private SessionManager? _session;
    private bool _busy;
    private bool _loadingProfiles;
    private bool _syncingApps;

    private Point _dragStartPoint;
    private AppEntry? _dragItem;

    public ObservableCollection<AppEntry> Apps { get; } = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;

        _settings = _store.Load();
        RefreshProfileItems();
        ReloadAppsFromProfile();

        TxtDelay.Text = _settings.LaunchDelayMs.ToString();
        UpdateStatus();
    }

    private async void BtnLaunchAll_Click(object sender, RoutedEventArgs e)
    {
        var selected = CurrentProfile().Apps.Where(a => a.Enabled).ToList();
        if (selected.Count == 0)
        {
            ShowInfo("Aucune application cochée dans le profil « " + CurrentProfile().Name + " ». Cochez au moins une application ou ajoutez-en une.");
            return;
        }

        await LaunchAsync(selected, "Lancer le profil « " + CurrentProfile().Name + " » (" + selected.Count + " application(s)) ?");
    }

    private async void BtnLaunchOne_Click(object sender, RoutedEventArgs e)
    {
        if (GetAppFromSender(sender) is not { } app)
        {
            return;
        }

        await LaunchAsync(new List<AppEntry> { app }, "Lancer « " + app.Name + " » ?");
    }

    private async Task LaunchAsync(IReadOnlyList<AppEntry> apps, string confirmTitle)
    {
        if (_busy)
        {
            return;
        }

        if (MessageBox.Show(this, confirmTitle, "Confirmation", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        SetBusy(true);
        try
        {
            _session ??= new SessionManager(_runner);
            var session = _session;
            var settings = CurrentSettings();
            var progress = new Progress<LaunchProgress>(p =>
            {
                StatusText.Text = p.Started
                    ? $"Lancement {p.Index}/{p.Total} : {p.AppName}…"
                    : $"Échec {p.Index}/{p.Total} : {p.AppName} — {p.Error}";
                StatusDot.Fill = p.Started ? (Brush)FindResource("BrushAccent") : (Brush)FindResource("BrushDanger");
            });

            await Task.Run(() => session.StartSession(apps, settings, progress));
            StatusText.Text = $"Session active : {session.TrackedProcessCount} processus suivi(s).";
            StatusDot.Fill = (Brush)FindResource("BrushSuccess");
        }
        catch (Exception ex)
        {
            ShowError("Le lancement a échoué : " + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void BtnKillAll_Click(object sender, RoutedEventArgs e)
    {
        if (_session is not { IsSessionActive: true })
        {
            ShowInfo("Aucune session active : rien à fermer.");
            return;
        }

        if (_busy)
        {
            return;
        }

        if (MessageBox.Show(
                this,
                "Fermer toutes les applications lancées et leurs processus liés ?",
                "Tout fermer",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        SetBusy(true);
        try
        {
            var session = _session;
            var progress = new Progress<KillProgress>(p =>
            {
                StatusText.Text = p.Killed
                    ? "« " + p.AppName + " » fermé."
                    : "Impossible de fermer « " + p.AppName + " » : " + p.Error;
                StatusDot.Fill = p.Killed ? (Brush)FindResource("BrushAccent") : (Brush)FindResource("BrushDanger");
            });

            var results = await Task.Run(() => session.EndSession(progress));
            var failures = results.Where(r => !r.Killed).ToList();
            if (failures.Count == 0)
            {
                StatusText.Text = "Toutes les applications de la session ont été fermées.";
                StatusDot.Fill = (Brush)FindResource("BrushSubText");
            }
            else
            {
                StatusText.Text = $"{failures.Count} application(s) n'ont pas pu être fermée(s).";
                StatusDot.Fill = (Brush)FindResource("BrushDanger");
                ShowWarning("N'ont pas pu être fermées :\n" + string.Join("\n", failures.Select(f => "• " + f.AppName + " (" + f.Error + ")")));
            }

            _session = null;
        }
        catch (Exception ex)
        {
            ShowError("La fermeture a échoué : " + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void BtnAdd_Click(object sender, RoutedEventArgs e)
    {
        var app = new AppEntry { Name = "Nouvelle application" };
        var dialog = new AppEditWindow(app) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            Apps.Add(app);
            SaveSettings();
            UpdateButtons();
            UpdateStatus();
        }
    }

    private void BtnEdit_Click(object sender, RoutedEventArgs e)
    {
        if (GetAppFromSender(sender) is not { } app)
        {
            return;
        }

        var dialog = new AppEditWindow(app) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            SaveSettings();
            UpdateButtons();
        }
    }

    private void BtnDelete_Click(object sender, RoutedEventArgs e)
    {
        if (GetAppFromSender(sender) is not { } app)
        {
            return;
        }

        if (MessageBox.Show(
                this,
                "Supprimer « " + app.Name + " » de la liste ?",
                "Supprimer",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        Apps.Remove(app);
        SaveSettings();
        UpdateButtons();
        UpdateStatus();
    }

    private void BtnUp_Click(object sender, RoutedEventArgs e)
    {
        if (GetAppFromSender(sender) is not { } app)
        {
            return;
        }

        var index = Apps.IndexOf(app);
        if (index > 0)
        {
            Apps.Move(index, index - 1);
            SaveSettings();
        }
    }

    private void BtnDown_Click(object sender, RoutedEventArgs e)
    {
        if (GetAppFromSender(sender) is not { } app)
        {
            return;
        }

        var index = Apps.IndexOf(app);
        if (index < Apps.Count - 1)
        {
            Apps.Move(index, index + 1);
            SaveSettings();
        }
    }

    private Profile CurrentProfile()
    {
        var profile = _settings.Profiles.FirstOrDefault(p => p.Id == (CmbProfiles.SelectedValue as Guid?))
            ?? _settings.ActiveProfile;
        if (profile is null)
        {
            profile = new Profile { Name = "Général" };
            _settings.Profiles.Add(profile);
            _settings.ActiveProfileId = profile.Id;
            RefreshProfileItems();
        }

        return profile;
    }

    private void RefreshProfileItems()
    {
        _loadingProfiles = true;
        CmbProfiles.ItemsSource = null;
        CmbProfiles.ItemsSource = _settings.Profiles;
        CmbProfiles.SelectedValue = _settings.ActiveProfileId;
        _loadingProfiles = false;
    }

    private void ReloadAppsFromProfile()
    {
        _syncingApps = true;
        Apps.Clear();
        foreach (var app in CurrentProfile().Apps)
        {
            Apps.Add(app);
        }

        _syncingApps = false;
        UpdateButtons();
    }

    private void CmbProfiles_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_loadingProfiles)
        {
            return;
        }

        if (CmbProfiles.SelectedValue is Guid id)
        {
            _settings.ActiveProfileId = id;
            SaveSettings();
        }

        ReloadAppsFromProfile();
    }

    private void BtnAddProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        var dialog = new ProfileNameWindow("Nouveau profil", "Nouveau profil") { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            var profile = new Profile { Name = dialog.ProfileName };
            _settings.Profiles.Add(profile);
            _settings.ActiveProfileId = profile.Id;
            RefreshProfileItems();
            SaveSettings();
            ReloadAppsFromProfile();
        }
    }

    private void BtnRenameProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        var profile = CurrentProfile();
        var dialog = new ProfileNameWindow("Renommer le profil", profile.Name) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            profile.Name = dialog.ProfileName;
            SaveSettings();
            UpdateStatus();
        }
    }

    private void BtnDeleteProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        var profile = CurrentProfile();
        if (MessageBox.Show(
                this,
                "Supprimer le profil « " + profile.Name + " » et sa liste d'applications ?\n" +
                "Les applications déjà lancées restent fermables via « Tout fermer ».",
                "Supprimer le profil",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        _settings.Profiles.Remove(profile);
        if (_settings.Profiles.Count == 0)
        {
            _settings.Profiles.Add(new Profile { Name = "Général" });
        }

        _settings.ActiveProfileId = _settings.Profiles[0].Id;
        RefreshProfileItems();
        SaveSettings();
        ReloadAppsFromProfile();
    }

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        SaveSettings();
        StatusText.Text = "Liste enregistrée — profil « " + CurrentProfile().Name + " » (" + Apps.Count + " application(s)).";
        StatusDot.Fill = (Brush)FindResource("BrushSuccess");
    }

    private void ChkEnabled_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncingApps || !IsLoaded)
        {
            return;
        }

        UpdateButtons();
        SaveSettings();
    }

    private void TxtDelay_LostFocus(object sender, RoutedEventArgs e)
    {
        if (int.TryParse(TxtDelay.Text, out var delay))
        {
            _settings.LaunchDelayMs = delay;
        }

        TxtDelay.Text = _settings.LaunchDelayMs.ToString();
        SaveSettings();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_session is not { IsSessionActive: true } || _busy)
        {
            return;
        }

        var choice = MessageBox.Show(
            this,
            "Des applications de la session sont encore ouvertes.\n\n" +
            "Oui : les fermer puis quitter.\n" +
            "Non : quitter en les laissant ouvertes.\n" +
            "Annuler : revenir à l'application.",
            "Session active",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);

        if (choice == MessageBoxResult.Cancel)
        {
            e.Cancel = true;
            return;
        }

        if (choice == MessageBoxResult.Yes)
        {
            _session.EndSession();
            _session = null;
        }
    }

    private void AppsList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsWithinInteractiveControl(e.OriginalSource as DependencyObject))
        {
            _dragItem = null;
            return;
        }

        _dragStartPoint = e.GetPosition(null);
        _dragItem = GetAppFromElement(e.OriginalSource as DependencyObject);
    }

    private void AppsList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragItem is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var position = e.GetPosition(null);
        if (Math.Abs(position.X - _dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(position.Y - _dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var dragged = _dragItem;
        _dragItem = null;
        var data = new DataObject(DragDataFormat, dragged);
        DragDrop.DoDragDrop(AppsList, data, DragDropEffects.Move);
    }

    private void AppsList_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DragDataFormat) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void AppsList_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DragDataFormat) || e.Data.GetData(DragDataFormat) is not AppEntry dragged)
        {
            return;
        }

        var target = GetAppFromElement(e.OriginalSource as DependencyObject);
        if (target is null || ReferenceEquals(target, dragged))
        {
            return;
        }

        var oldIndex = Apps.IndexOf(dragged);
        var newIndex = Apps.IndexOf(target);
        if (oldIndex < 0 || newIndex < 0)
        {
            return;
        }

        if (AppsList.ItemContainerGenerator.ContainerFromItem(target) is FrameworkElement container)
        {
            var midPoint = container.ActualHeight / 2;
            if (e.GetPosition(container).Y > midPoint && newIndex < Apps.Count - 1)
            {
                newIndex++;
            }
        }

        if (oldIndex < newIndex)
        {
            newIndex--;
        }

        if (newIndex != oldIndex)
        {
            Apps.Move(oldIndex, newIndex);
            SaveSettings();
        }
    }

    private static bool IsWithinInteractiveControl(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ButtonBase or CheckBox or TextBox)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private AppEntry? GetAppFromElement(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is System.Windows.Controls.ListBoxItem { Content: AppEntry app })
            {
                return app;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private AppEntry? GetAppFromSender(object sender)
    {
        return (sender as FrameworkElement)?.DataContext as AppEntry;
    }

    private AppSettings CurrentSettings()
    {
        var profile = CurrentProfile();
        profile.Apps = Apps.ToList();
        _settings.ActiveProfileId = profile.Id;
        return _settings;
    }

    private void SaveSettings()
    {
        try
        {
            var profile = CurrentProfile();
            profile.Apps = Apps.ToList();
            _settings.ActiveProfileId = profile.Id;
            _store.Save(_settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowWarning("Impossible d'enregistrer les réglages : " + ex.Message);
        }
    }

    private void UpdateStatus()
    {
        if (_session is { IsSessionActive: true })
        {
            StatusText.Text = $"Session active : {_session.TrackedProcessCount} processus suivi(s).";
            StatusDot.Fill = (Brush)FindResource("BrushSuccess");
        }
        else
        {
            var profile = CurrentProfile();
            StatusText.Text = Apps.Count == 0
                ? "Profil « " + profile.Name + " » : vide. Ajoutez vos applications avec « Ajouter »."
                : "Prêt — profil « " + profile.Name + " » : " + Apps.Count + " application(s).";
            StatusDot.Fill = (Brush)FindResource("BrushSubText");
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        UpdateButtons();
        if (!busy)
        {
            UpdateStatus();
        }
    }

    private void UpdateButtons()
    {
        BtnLaunchAll.IsEnabled = !_busy && Apps.Any(a => a.Enabled);
        BtnKillAll.IsEnabled = !_busy && _session is { IsSessionActive: true };
        BtnAdd.IsEnabled = !_busy;
        BtnSave.IsEnabled = !_busy;
    }

    private void ShowInfo(string message) => MessageBox.Show(this, message, "Session Launcher", MessageBoxButton.OK, MessageBoxImage.Information);

    private void ShowWarning(string message) => MessageBox.Show(this, message, "Session Launcher", MessageBoxButton.OK, MessageBoxImage.Warning);

    private void ShowError(string message) => MessageBox.Show(this, message, "Session Launcher", MessageBoxButton.OK, MessageBoxImage.Error);
}
