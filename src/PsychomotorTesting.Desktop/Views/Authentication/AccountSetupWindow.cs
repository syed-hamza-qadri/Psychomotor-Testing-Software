using System.Windows;
using System.Windows.Controls;
using PsychomotorTesting.Desktop.Views.Preview;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;

namespace PsychomotorTesting.Desktop.Views.Authentication;

internal sealed class AccountSetupWindow : Window
{
    private bool _busy;
    internal AccountSetupWindow(string title, Action<string,string> create,string initialUsername="",bool passwordOptional=false)
    {
        ApplyTheme(this);
        Title = title; Width = 470; SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = White; ShowInTaskbar = false;
        var username = Input(initialUsername, 360); username.MaxLength = 64;
        PasswordBox PasswordField() => new()
        {
            Width = 360, MaxLength = 128
        };
        var password = PasswordField(); var confirmation = PasswordField();
        var status = Text("",13,false,B("#9B1226"));
        var save = Button(passwordOptional?"Save changes":"Create account", null, true); save.IsEnabled = true;
        var cancel = Button("Cancel", Close);
        save.Click += async (_,_) =>
        {
            if (_busy) return;
            if (password.Password != confirmation.Password)
            { status.Text = "Passwords do not match."; return; }
            if (password.Password.Length < 8 && !(passwordOptional && password.Password.Length==0))
            { status.Text = "Choose a password of at least 8 characters."; return; }
            var name = username.Text; var pass = password.Password;
            password.Clear(); confirmation.Clear();
            _busy = true; Views.Preview.Motion.SetBusy(save, true, "Saving…"); cancel.IsEnabled = false;
            try { await Task.Run(() => create(name,pass)); _busy = false; DialogResult = true; }
            catch (ArgumentException ex) { status.Text = ex.Message; }
            catch { status.Text = "Account changes were not completed."; }
            finally { _busy = false; Views.Preview.Motion.SetBusy(save, false); cancel.IsEnabled = true; }
        };
        Closing += (_,e) => { if (_busy) e.Cancel = true; };
        var panel = Stack(Text(title,24,true),Gap(6),Note(passwordOptional?"Leave password blank to keep the current password. New passwords: 8–128 characters.":"Authentication staging. Use a unique test password of 8–128 characters."),
            Gap(),Field("Username",username),Field("Password",password),Field("Confirm password",confirmation),
            status,Gap(6),Row(save,cancel));
        panel.Margin = new Thickness(26); Content = panel;
        Loaded += (_,_) => username.Focus();
    }
}
