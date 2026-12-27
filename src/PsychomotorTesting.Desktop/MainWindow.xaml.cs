
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using PsychomotorTesting.Infrastructure.Authentication;
using PsychomotorTesting.Desktop.Views.Authentication;

namespace PsychomotorTesting.Desktop;

public partial class MainWindow : Window
{
    private bool _isPasswordVisible;
    private bool _isSynchronizing;

    private readonly StagingAuthentication? _auth;
    private SignInMode _mode = SignInMode.Operator;
    private bool _needsSetup, _busy;

    public MainWindow() : this(null) { }

    internal MainWindow(StagingAuthentication? auth)
    {
        _auth = auth;
        InitializeComponent();
        _busy = _auth is not null;
        UpdateMode();

        Loaded += async (_, _) =>
        {
            UsernameInput.Focus();
            if (_auth is null) return;
            try
            {
                _needsSetup = await Task.Run(_auth.RequiresAdministratorSetup);
                _mode = _needsSetup ? SignInMode.Administrator : SignInMode.Operator;
                _busy = false;
                UpdateMode();
                ShowStatus(_needsSetup
                    ? "First run: create an administrator for authentication testing."
                    : "Authentication staging — use test credentials only.");
            }
            catch { _busy = true; UpdateMode(); ShowStatus("Authentication storage unavailable. Close the application and check the staging database."); }
        };
        Deactivated += (_, _) => HidePassword();
        if (Content is UIElement hidden) Views.Preview.Motion.HideUntilLoaded(hidden);
        Loaded += (_, _) => { if (Content is UIElement root) Views.Preview.Motion.FadeIn(root, 240); };
    }

    private void ShowStatus(string message)
    {
        LoginStatus.Text = message;
        LoginStatus.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateMode()
    {
        bool admin = _mode == SignInMode.Administrator;
        ModeTitle.Text = admin ? "Administrator sign in" : "Operator sign in";
        ModeIcon.Data = (Geometry)FindResource(admin ? "ShieldIcon" : "UserIcon");
        SwitchModeButton.Content = admin ? "Switch to Operator Mode" : "Switch to Administration Mode";
        SwitchModeButton.IsEnabled = !_busy && !_needsSetup;
        SignInButton.IsEnabled = _auth is not null && !_busy && !_needsSetup;
        InitialSetupButton.Visibility = _needsSetup ? Visibility.Visible : Visibility.Collapsed;
        InitialSetupButton.IsEnabled = !_busy;
        RestoreButton.Visibility = _needsSetup ? Visibility.Visible : Visibility.Collapsed;
        RestoreButton.IsEnabled = !_busy;
    }

    private void SwitchMode_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _needsSetup) return;
        _mode = _mode == SignInMode.Operator ? SignInMode.Administrator : SignInMode.Operator;
        HidePassword();
        UsernameInput.Clear(); PasswordInput.Clear(); VisiblePasswordInput.Clear();
        ShowStatus(_auth is null ? "" : "Authentication staging — use test credentials only.");
        UpdateMode(); UsernameInput.Focus();
    }

    // Restore from a portable backup. Only a profile without an administrator is replaced, so existing data can never be overwritten here.
    private async void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (_auth is null || !_needsSetup || _busy) return;
        var auth = _auth;
        var pick = new Microsoft.Win32.OpenFileDialog { Filter = "Portable encrypted backup (*.zip)|*.zip" };
        if (pick.ShowDialog(this) != true) return;
        var key = new Views.Preview.RecoveryKeyDialog(this, null);
        if (key.ShowDialog() != true) return;
        _busy = true; UpdateMode();
        try
        {
            await Task.Run(() => auth.RestoreIntoEmptyProfile(pick.FileName, key.KeyText));
            Views.Preview.ThemedDialog.Info(this, "Restore complete", "The data was restored. The application will close now. Open it again and sign in with the restored account.");
            Application.Current.Shutdown(0);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Fault("portable-restore", ex);
            Views.Preview.ThemedDialog.Info(this, "Restore not completed", "Check the recovery key and the backup file. The application will close now. Open it again to retry.");
            Application.Current.Shutdown(1);
        }
    }

    private async void InitialSetup_Click(object sender, RoutedEventArgs e)
    {
        if (_auth is null || !_needsSetup || _busy) return;
        var dialog = new AccountSetupWindow("Create first administrator", _auth.CreateInitialAdministrator) { Owner = this };
        dialog.ShowDialog();
        _busy = true; UpdateMode();
        try
        {
            _needsSetup = await Task.Run(_auth.RequiresAdministratorSetup);
            _busy = false; UpdateMode();
            if (!_needsSetup) ShowStatus("Administrator created. Sign in using your test credentials.");
        }
        catch { _busy = true; UpdateMode(); ShowStatus("Unable to verify setup. Restart the application."); }
    }

    private async void SignIn_Click(object sender, RoutedEventArgs e)
    {
        if (_auth is null || _busy || _needsSetup) return;
        HidePassword();
        var username = UsernameInput.Text;
        var password = PasswordInput.Password;
        var mode = _mode;
        PasswordInput.Clear(); VisiblePasswordInput.Clear();
        _busy = true; UpdateMode(); ShowStatus("Checking credentials...");
        Views.Preview.Motion.SetBusy(SignInButton, true, "Signing in…", System.Windows.Media.Brushes.White);
        try
        {
            var session = await Task.Run(() => _auth.SignIn(username, password, mode));
            if (session is null) { ShowStatus("Sign-in failed. Check your credentials and selected mode, or try again later."); return; }
            var workspace = new PsychomotorTesting.Desktop.Views.Preview.WorkspaceWindow(_auth, session);
            System.Windows.Application.Current.MainWindow = workspace;
            workspace.Show(); Close();
        }
        catch { ShowStatus("Sign-in unavailable. Check the local authentication storage."); }
        finally { Views.Preview.Motion.SetBusy(SignInButton, false); _busy = false; UpdateMode(); }
    }

    // PASSWORD PLACEHOLDER

    private void PasswordInput_PasswordChanged(
        object sender,
        RoutedEventArgs e)
    {
        if (_isSynchronizing || PasswordPlaceholder is null)
            return;

        PasswordPlaceholder.Visibility =
            string.IsNullOrEmpty(PasswordInput.Password)
                ? Visibility.Visible
                : Visibility.Collapsed;
    }

    // VISIBLE PASSWORD INPUT

    private void VisiblePasswordInput_TextChanged(
        object sender,
        TextChangedEventArgs e)
    {
        if (_isSynchronizing ||
            !_isPasswordVisible ||
            PasswordInput is null ||
            PasswordPlaceholder is null)
            return;

        _isSynchronizing = true;

        try
        {
            PasswordInput.Password =
                VisiblePasswordInput.Text;

            PasswordPlaceholder.Visibility =
                string.IsNullOrEmpty(VisiblePasswordInput.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }
        finally
        {
            _isSynchronizing = false;
        }
    }

    // SHOW OR HIDE PASSWORD

    private void PasswordVisibilityButton_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_isPasswordVisible)
        {
            HidePassword();
            PasswordInput.Focus();
            return;
        }

        _isSynchronizing = true;

        try
        {
            _isPasswordVisible = true;

            VisiblePasswordInput.Text =
                PasswordInput.Password;

            PasswordInput.Visibility =
                Visibility.Collapsed;

            VisiblePasswordInput.Visibility =
                Visibility.Visible;

            PasswordVisibilityIcon.Data =
                (Geometry)FindResource("EyeOffIcon");

            PasswordVisibilityButton.ToolTip =
                "Hide password";

            AutomationProperties.SetName(
                PasswordVisibilityButton,
                "Hide password");

            VisiblePasswordInput.Focus();

            VisiblePasswordInput.CaretIndex =
                VisiblePasswordInput.Text.Length;
        }
        finally
        {
            _isSynchronizing = false;
        }
    }

    // AUTOMATICALLY HIDE PASSWORD

    private void HidePassword()
    {
        if (!_isPasswordVisible)
            return;

        _isSynchronizing = true;

        try
        {
            PasswordInput.Password =
                VisiblePasswordInput.Text;

            _isPasswordVisible = false;

            VisiblePasswordInput.Visibility =
                Visibility.Collapsed;

            VisiblePasswordInput.Clear();

            PasswordInput.Visibility =
                Visibility.Visible;

            PasswordVisibilityIcon.Data =
                (Geometry)FindResource("EyeIcon");

            PasswordVisibilityButton.ToolTip =
                "Show password";

            AutomationProperties.SetName(
                PasswordVisibilityButton,
                "Show password");

            PasswordPlaceholder.Visibility =
                string.IsNullOrEmpty(PasswordInput.Password)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }
        finally
        {
            _isSynchronizing = false;
        }
    }
}
