
using System;
using System.Threading.Tasks;
using System.Windows;
using PsychomotorTesting.Infrastructure.Authentication;

namespace PsychomotorTesting.Desktop;

public partial class App : System.Windows.Application
{
    private StagingAuthentication? _staging;

    protected override void OnExit(ExitEventArgs e)
    {
        _staging?.Dispose();
        base.OnExit(e);
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Resources["UiFont"]=Views.Preview.PreviewUi.UiFont;
        // A fault inside one timer tick or button handler must not close the whole program in the middle of a test.
        // It is logged and the program carries on; the module keeps its own state.
        DispatcherUnhandledException+=(_,args)=>{DiagnosticLog.Fault("dispatcher-unhandled",args.Exception);args.Handled=true;};
        AppDomain.CurrentDomain.UnhandledException+=(_,args)=>{if(args.ExceptionObject is Exception ex)DiagnosticLog.Fault("process-unhandled",ex);};
        TaskScheduler.UnobservedTaskException+=(_,args)=>DiagnosticLog.Fault("task-unobserved",args.Exception);

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Views.SplashScreen? splash=null;

        try
        {
            if (Array.Exists(e.Args,arg=>arg=="--restore-portable"))
            {
                var pick=new Microsoft.Win32.OpenFileDialog{Filter="Portable encrypted backup (*.zip)|*.zip"};
                if(pick.ShowDialog()!=true){Shutdown(0);return;}
                var key=new Views.Preview.RecoveryKeyDialog(null,null);
                if(key.ShowDialog()!=true){Shutdown(0);return;}
                try
                {
                    await Task.Run(()=>StagingAuthentication.RestorePortableBackup(pick.FileName,key.KeyText));
                    Views.Preview.ThemedDialog.Info(null,"Restore complete","Open the application normally and sign in using the restored account.");
                    Shutdown(0);
                }
                catch(Exception ex){DiagnosticLog.Fault("portable-restore",ex);Views.Preview.ThemedDialog.Info(null,"Restore not completed","Check the recovery key and backup. Restore requires a new application data profile; existing data is not overwritten.");Shutdown(1);}
                return;
            }
#if DEBUG
            if (Array.Exists(e.Args,arg=>arg=="--verify-workspace"))
            {
                try{var result=await Task.Run(WorkspaceVerification.Run);MessageBox.Show(result,"Workspace verification — PASS");Shutdown(0);}
                catch(Exception ex){DiagnosticLog.Fault("workspace-verification",ex);MessageBox.Show("Workspace verification failed: "+ex.GetType().Name,"Workspace verification — FAIL");Shutdown(1);}
                return;
            }
            if (Array.Exists(e.Args, arg => arg == "--verify-assessment-review"))
            {
                try
                {
                    var report=await Task.Run(AssessmentReviewVerification.Run);
                    MessageBox.Show(report,"Assessment storage verification — PASS",MessageBoxButton.OK,MessageBoxImage.Information);
                    Shutdown(0);
                }
                catch(Exception ex)
                {
                    MessageBox.Show("Assessment storage verification failed: "+ex.GetType().Name,"Assessment storage verification — FAIL",MessageBoxButton.OK,MessageBoxImage.Error);
                    Shutdown(1);
                }
                return;
            }
            if (Array.Exists(e.Args, arg => arg == "--verify-candidates"))
            {
                try
                {
                    var report=await Task.Run(CandidateVerification.Run);
                    MessageBox.Show(report,"Candidate storage verification — PASS",MessageBoxButton.OK,MessageBoxImage.Information);
                    Shutdown(0);
                }
                catch(Exception ex)
                {
                    var detail=ex is InvalidOperationException&&ex.Message.StartsWith("Candidate verification failed: ",StringComparison.Ordinal)
                        ?ex.Message: ex is Microsoft.Data.Sqlite.SqliteException sql?$"SQLite error {sql.SqliteErrorCode}":ex.GetType().Name;
                    MessageBox.Show("Candidate storage verification failed: "+detail,"Candidate storage verification — FAIL",MessageBoxButton.OK,MessageBoxImage.Error);
                    Shutdown(1);
                }
                return;
            }
            if (Array.Exists(e.Args, arg => arg == "--verify-auth"))
            {
                try
                {
                    var report = await Task.Run(AuthenticationVerification.Run);
                    MessageBox.Show(report, "Authentication verification — PASS", MessageBoxButton.OK, MessageBoxImage.Information);
                    Shutdown(0);
                }
                catch (Exception ex)
                {
                    var detail = ex is InvalidOperationException && ex.Message.StartsWith("Authentication verification failed: ", StringComparison.Ordinal)
                        ? ex.Message : ex is Microsoft.Data.Sqlite.SqliteException sqlite ? $"SQLite error {sqlite.SqliteErrorCode}" :
                        ex is System.ComponentModel.Win32Exception win32 ? $"Windows error {win32.NativeErrorCode}" : ex.GetType().Name;
                    MessageBox.Show("Authentication verification failed: " + detail,
                        "Authentication verification — FAIL", MessageBoxButton.OK, MessageBoxImage.Error);
                    Shutdown(1);
                }
                return;
            }
            if (Array.Exists(e.Args, arg => arg == "--verify-storage"))
            {
                try
                {
                    var report = await Task.Run(PsychomotorTesting.Infrastructure.Storage.StorageVerification.Run);
                    MessageBox.Show(report, "Local database verification — PASS", MessageBoxButton.OK, MessageBoxImage.Information);
                    Shutdown(0);
                }
                catch (Exception ex)
                {
                    // Never print a connection string or key. Error type is adequate for first-stage diagnostics.
                    var detail = ex is System.ComponentModel.Win32Exception win32 ? $" (Win32 error {win32.NativeErrorCode})" :
                        ex is Microsoft.Data.Sqlite.SqliteException sqlite ? $" (SQLite error {sqlite.SqliteErrorCode})" : "";
                    MessageBox.Show($"Storage verification failed: {ex.GetType().Name}{detail}. No production database was opened.",
                        "Local database verification — FAIL", MessageBoxButton.OK, MessageBoxImage.Error);
                    Shutdown(1);
                }
                return;
            }
            // Explicit design-only route; never enabled in a Release build.
            if (Array.Exists(e.Args, arg => arg == "--ui-preview"))
            {
                var preview = new Views.Preview.WorkspaceWindow();
                MainWindow = preview;
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                preview.Show();
                return;
            }
#endif
            // Display the startup splash screen
            splash = new Views.SplashScreen();

            splash.Show();

            // Preserve splash presentation while loading the encrypted store.
            var minimumSplash=Task.Delay(2500);

            // The encrypted account and assessment storage opens in every build. A Debug build opens it only with --auth-staging.
#if DEBUG
            if (Array.Exists(e.Args, arg => arg == "--auth-staging"))
                _staging = await Task.Run(StagingAuthentication.Open);
#else
            _staging = await Task.Run(StagingAuthentication.Open);
#endif
            await minimumSplash;
            var login = new MainWindow(_staging);

            MainWindow = login;

            login.WindowState = WindowState.Maximized;

            // Configure normal application shutdown
            ShutdownMode = ShutdownMode.OnMainWindowClose;

            // Display the login screen
            login.Show();

            // Close the splash screen
            splash.Close();
        }
        catch (Exception ex)
        {
            DiagnosticLog.Fault("startup",ex);
            // The splash screen is closed first, otherwise the error dialog can open hidden behind it.
            try{splash?.Close();}catch(Exception closeEx){DiagnosticLog.Fault("startup-splash-close",closeEx);}
            try
            {
                Views.Preview.ThemedDialog.Info(null,"Application startup error",
                    $"Startup failed: {ex.GetType().Name}. Check configuration and local storage.");
            }
            catch { MessageBox.Show("Startup failed. Check configuration and local storage.","Application startup error"); }

            Shutdown(1);
        }
    }
}
