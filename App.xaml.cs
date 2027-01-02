using System.Diagnostics;
using System.IO;
using System.Net;
using System.Windows;

namespace NovaLauncher;

public partial class App : Application
{
    private const string GitHubOwner = "BurakX31";
    private const string GitHubRepository = "NovaClient";

    protected override void OnStartup(StartupEventArgs e)
    {
        ServicePointManager.DefaultConnectionLimit = 512;

        if (e.Args.Length > 0 && string.Equals(e.Args[0], "--apply-update", StringComparison.Ordinal))
        {
            try { UpdateService.ApplyAndRestart(e.Args); }
            catch (Exception ex) { MessageBox.Show("Nova güncellemesi uygulanamadı: " + ex.GetBaseException().Message, "Nova Launcher", MessageBoxButton.OK, MessageBoxImage.Error); }
            Shutdown();
            return;
        }

        base.OnStartup(e);
        var window = new MainWindow(GitHubOwner, GitHubRepository);
        MainWindow = window;
        window.Show();
    }
}
