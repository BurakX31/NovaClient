using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace NovaLauncher;

public partial class MainWindow
{
    private void CloseToolsPage()
    {
        ToolsPage.Visibility = Visibility.Collapsed;
        ToolsNavButton.Background = Brushes.Transparent;
    }

    private void ToolsNavButton_Click(object sender, RoutedEventArgs e)
    {
        HomePage.Visibility = Visibility.Collapsed;
        ModsPage.Visibility = Visibility.Collapsed;
        AppearancePage.Visibility = Visibility.Collapsed;
        HomeNavButton.Background = Brushes.Transparent;
        ModsNavButton.Background = Brushes.Transparent;
        AppearanceNavButton.Background = Brushes.Transparent;
        ToolsNavButton.SetResourceReference(BackgroundProperty, "Tone17251F");
        ToolsPage.Visibility = Visibility.Visible;
        BreadcrumbText.Text = "NOVA  /  Nova araçları";
        InspectGame();
    }

    private void InspectGame_Click(object sender, RoutedEventArgs e) => InspectGame();

    private void InspectGame()
    {
        try
        {
            var version = VersionBox.SelectedItem as string;
            var mods = Path.Combine(_gameDirectory, "mods");
            var count = Directory.Exists(mods) ? Directory.EnumerateFiles(mods, "*.jar").Count() : 0;
            var versionPath = version is null ? null : Path.Combine(_gameDirectory, "versions", version, version + ".json");
            var installed = versionPath is not null && File.Exists(versionPath);
            var log = Path.Combine(_gameDirectory, "logs", "latest.log");
            var logState = File.Exists(log) ? File.GetLastWriteTime(log).ToString("dd.MM.yyyy HH:mm") : "henüz yok";
            ToolsSummary.Text = $"Sürüm: {version ?? "seçilmedi"} · Oyun profili: {(installed ? "kurulu" : "henüz kurulu değil")} · {count} mod dosyası · Son kayıt: {logState}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { ToolsSummary.Text = "Kurulum bilgileri okunamadı · " + FriendlyError(ex); }
    }

    private async void RepairGame_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _gameProcess is { HasExited: false })
        { ToolsSummary.Text = "Önce çalışan oyunu veya indirmeyi bitir."; return; }
        if (VersionBox.SelectedItem is not string version)
        { ToolsSummary.Text = "Önce ana sayfadan bir Minecraft sürümü seç."; return; }
        SetBusy(true, "Minecraft dosyaları kontrol ediliyor…");
        ToolsPage.IsEnabled = false;
        try
        {
            await _launcher.InstallAsync(version);
            var fabric = FindInstalledFabricProfile(version);
            if (fabric is not null) await _launcher.InstallAsync(fabric);
            InspectGame();
            ToolsSummary.Text += " · Oyun dosyası kurulumu tamamlandı.";
            StatusText.Text = "Oyun dosyaları hazırlandı.";
        }
        catch (Exception ex) { ToolsSummary.Text = "Dosyalar tamamlanamadı · " + FriendlyError(ex); StatusText.Text = ToolsSummary.Text; }
        finally { ToolsPage.IsEnabled = true; SetBusy(false); }
    }

    private void RamPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string value } && int.TryParse(value, out var ram))
        {
            RamSlider.Value = ram;
            StatusText.Text = $"Bellek profili · {ram} GB seçildi.";
        }
    }

    private async void BackupMods_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var directory = Path.Combine(_gameDirectory, "mods");
        try
        {
            if (!Directory.Exists(directory) || !Directory.EnumerateFiles(directory, "*.jar").Any())
            { StatusText.Text = "Yedeklenecek mod bulunamadı."; return; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { StatusText.Text = "Mod klasörü okunamadı · " + FriendlyError(ex); return; }
        var dialog = new SaveFileDialog { Filter = "ZIP arşivi (*.zip)|*.zip", FileName = $"Nova-modlar-{DateTime.Now:yyyyMMdd-HHmm}.zip", DefaultExt = ".zip" };
        if (dialog.ShowDialog(this) != true) return;
        var destination = dialog.FileName;
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        SetBusy(true, "Mod yedeği hazırlanıyor…");
        ToolsPage.IsEnabled = false;
        try
        {
            await Task.Run(() =>
            {
                using (var archive = ZipFile.Open(temporary, ZipArchiveMode.Create))
                    foreach (var file in Directory.EnumerateFiles(directory, "*.jar"))
                        archive.CreateEntryFromFile(file, Path.GetFileName(file), CompressionLevel.Fastest);
                File.Move(temporary, destination, overwrite: true);
            });
            StatusText.Text = "Mod yedeği kaydedildi · " + Path.GetFileName(destination);
        }
        catch (Exception ex) { StatusText.Text = "Yedek oluşturulamadı · " + FriendlyError(ex); }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            ToolsPage.IsEnabled = true;
            SetBusy(false);
        }
    }

    private void OpenLog_Click(object sender, RoutedEventArgs e)
    {
        var path = Path.Combine(_gameDirectory, "logs", "latest.log");
        if (!File.Exists(path)) { StatusText.Text = "Henüz oyun kaydı yok."; return; }
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { StatusText.Text = "Kayıt açılamadı · " + FriendlyError(ex); }
    }
}
