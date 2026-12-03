Warning: truncated output (original token count: 13293)
Total output lines: 998

using System.IO;
using System.Buffers.Binary;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.Installers;
using CmlLib.Core.ProcessBuilder;

namespace NovaClient;

public partial class MainWindow : Window
{
    private static readonly HttpClient Web = CreateHttpClient();
    private readonly string _gameDirectory;
    private readonly string _profileStorePath;
    private readonly string _cosmeticsDirectory;
    private readonly string _skinPath;
    private readonly string _capePath;
    private readonly string _updateOwner;
    private readonly string _updateRepository;
    private readonly List<string> _offlineProfiles = new();
    private string? _activeOfflineProfile;
    private readonly MinecraftLauncher _launcher;
    private readonly JELoginHandler _loginHandler;
    private readonly DiscordPresence _discordPresence = new();
    private MSession? _session;
    private System.Diagnostics.Process? _gameProcess;
    private IntPtr _gameIconHandle;
    private CancellationTokenSource? _launchCts;
    private bool _busy;

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NovaClient/0.2 (Minecraft launcher)");
        return client;
    }

    [DllImport("user32.dll", EntryPoint = "LoadImageW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadIconFromFile(IntPtr instance, string fileName, uint imageType, int width, int height, uint flags);

    [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendWindowMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    public MainWindow(string updateOwner, string updateRepository)
    {
        InitializeComponent();
        _updateOwner = updateOwner;
        _updateRepository = updateRepository;
        var novaDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NovaClient");
        Directory.CreateDirectory(novaDirectory);
        _profileStorePath = Path.Combine(novaDirectory, "accounts.json");
        _cosmeticsDirectory = Path.Combine(novaDirectory, "cosmetics");
        Directory.CreateDirectory(_cosmeticsDirectory);
        _skinPath = Path.Combine(_cosmeticsDirectory, "skin.png");
        _capePath = Path.Combine(_cosmeticsDirectory, "cape.png");
        _gameDirectory = Path.Combine(novaDirectory, "game");
        Directory.CreateDirectory(_gameDirectory);
        LoadCosmetics();
        UnhideMods();
        var path = new MinecraftPath(_gameDirectory);
        _launcher = new MinecraftLauncher(path);
        _loginHandler = JELoginHandlerBuilder.BuildDefault();
        LoadOfflineProfiles();
        LoadVersions();
    }

    private async void LoadVersions()
    {
        try
        {
            SetBusy(true, "Minecraft sürümleri kontrol ediliyor…");
            var versions = await _launcher.GetAllVersionsAsync();
            var releases = versions.Where(v => v.Type is not null && string.Equals(v.Type, "release", StringComparison.OrdinalIgnoreCase))
                .Select(v => v.Name).OfType<string>().Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
            VersionBox.ItemsSource = releases;
            var firstRelease = releases.FirstOrDefault();
            if (firstRelease is not null)
            {
                VersionBox.SelectedIndex = 0;
                VersionValue.Text = firstRelease;
                StatusText.Text = $"Hazır · {releases.Count} resmî sürüm bulundu";
            }
            else StatusText.Text = "Sürüm listesi alınamadı. İnternet bağlantını kontrol et.";
        }
        catch (Exception ex) { StatusText.Text = "Sürümler yüklenemedi: " + FriendlyError(ex); }
        finally { SetBusy(false); }

        SetBusy(true, "Nova Client güncellemeleri kontrol ediliyor…");
        var updating = await UpdateService.CheckAndStartAsync(_updateOwner, _updateRepository, ShowUpdateProgress);
        if (updating)
        {
            StatusText.Text = "Güncelleme uygulanıyor; Nova Client birazdan yeniden açılacak…";
            Application.Current.Shutdown();
            return;
        }
        SetBusy(false);
    }

    private void ShowUpdateProgress(string message, int? percent)
    {
        if (percent == -1)
        {
            UpdateOverlay.Visibility = Visibility.Collapsed;
            SetBusy(false, message);
            return;
        }

        UpdateOverlay.Visibility = Visibility.Visible;
        UpdateStatusText.Text = message;
        UpdateProgressBar.IsIndeterminate = percent is null;
        if (percent is int value)
        {
            UpdateProgressBar.Value = Math.Clamp(value, 0, 100);
            UpdatePercentText.Text = $"%{value} tamamlandı";
        }
        else UpdatePercentText.Text = "İndirme hazırlanıyor…";
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        SetBusy(true, "Microsoft hesabı için güvenli giriş açılıyor…");
        try
        {
            _session = await _loginHandler.Authenticate();
            _activeOfflineProfile = null;
            SaveOfflineProfiles();
            SyncOfflineSkinForActiveProfile();
            SyncOfflineCapeForActiveProfile();
            AccountName.Text = _session.Username;
            AccountState.Text = "Microsoft hesabı bağlı";
            ProfileValue.Text = "Microsoft hesabı";
            ProfileHint.Text = _session.Username;
            LoginButton.Content = "MICROSOFT HESAP EKLE";
            StatusText.Text = $"Hoş geldin, {_session.Username}. Oyuna hazırsın.";
        }
        catch (Exception ex) { StatusText.Text = "Giriş tamamlanamadı: " + FriendlyError(ex); }
        finally { SetBusy(false); }
    }

    private void ProfilesButton_Click(object sender, RoutedEventArgs e)
    {
        ShowOfflineProfileManager();
    }

    private void OpenModsFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var modsDirectory = Path.Combine(_gameDirectory, "mods");
            Directory.CreateDirectory(modsDirectory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = modsDirectory, UseShellExecute = true });
            StatusText.Text = "Minecraft mods klasörü açıldı. Birden fazla .jar dosyasını buraya kopyalayabilirsin.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            StatusText.Text = "Mods klasörü açılamadı: " + FriendlyError(ex);
        }
    }

    private void DemoButton_Click(object sender, RoutedEventArgs e)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.2.7";
        StatusText.Text = $"Deneme başarılı · Nova Client {version} butonu çalışıyor.";
        ProgressBar.Value = 0;
    }

    private void AppearanceNavButton_Click(object sender, RoutedEventArgs e)
    {
        BreadcrumbText.Text = "NOVA  /  Skin ve pelerin";
        HomePage.Visibility = Visibility.Collapsed;
        AppearancePage.Visibility = Visibility.Visible;
        HomeNavButton.Background = System.Windows.Media.Brushes.Transparent;
        HomeNavButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(154, 166, 165));
        AppearanceNavButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(23, 34,…9293 tokens truncated…ath.Combine(_gameDirectory, "mods");
            var files = root.GetProperty("files").EnumerateArray().Select(file => file.GetString()!).ToArray();
            foreach (var file in files)
                if (!File.Exists(Path.Combine(mods, file))) return null;
            if (IsNovaScreenVersion(minecraftVersion) &&
                !files.Any(IsYaclModFile)) return null;
            if (minecraftVersion == "1.21.11" &&
                !files.Any(file => file.StartsWith("nova-gameplay-1.21.11", StringComparison.OrdinalIgnoreCase))) return null;
            if (IsOfflineSkinsSupportedVersion(minecraftVersion) &&
                !files.Any(file => file.StartsWith("offlineskins-reloaded-", StringComparison.OrdinalIgnoreCase))) return null;
            var profileId = root.GetProperty("profileId").GetString();
            return profileId is not null && File.Exists(Path.Combine(_gameDirectory, "versions", profileId, profileId + ".json")) ? profileId : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or KeyNotFoundException) { return null; }

    }

    private void CleanupOrphanedManagedMods(string minecraftVersion)
    {
        var statePath = Path.Combine(_gameDirectory, "nova-mods.json");
        var modsDirectory = Path.Combine(_gameDirectory, "mods");
        try
        {
            if (!File.Exists(statePath) || !Directory.Exists(modsDirectory)) return;
            using var state = JsonDocument.Parse(File.ReadAllText(statePath));
            var root = state.RootElement;
            if (!string.Equals(root.GetProperty("minecraftVersion").GetString(), minecraftVersion, StringComparison.OrdinalIgnoreCase) ||
                !root.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array) return;
            var installedNames = files.EnumerateArray().Select(file => file.GetString()).Where(name => name is not null)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var managedPrefixes = new[] { "fabric-api-", "keycps-", "collective-", "simplemenu-", "simple-menu-", "chat_heads-", "chat-heads-", "nova-gameplay-", "offlineskins-", "offline-skins-", "offlineskins-reloaded-", "yet_another_config_lib_v3-", "yacl-", "placeholder-api-", "modmenu-" };
            foreach (var path in Directory.EnumerateFiles(modsDirectory, "*.jar"))
            {
                var name = Path.GetFileName(path);
                if (!installedNames.Contains(name) && managedPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                    File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException) { }
    }

    private static bool IsOfflineSkinsSupportedVersion(string version) =>
        version is "26.2" or "26.3" ||
        version.StartsWith("26.1", StringComparison.OrdinalIgnoreCase) ||
        (version.StartsWith("1.21.", StringComparison.OrdinalIgnoreCase) &&
         int.TryParse(version.AsSpan("1.21.".Length), out var minor) && minor is >= 6 and <= 11);

    private static bool IsYaclModFile(string fileName) =>
        fileName.StartsWith("yet_another_config_lib_v3-", StringComparison.OrdinalIgnoreCase) ||
        fileName.StartsWith("yacl-", StringComparison.OrdinalIgnoreCase);

    private static async Task<(string Name, byte[] Bytes)> DownloadModrinthFileAsync(string project, string minecraftVersion)
    {
        var versions = Uri.EscapeDataString(JsonSerializer.Serialize(new[] { minecraftVersion }));
        var loaders = Uri.EscapeDataString(JsonSerializer.Serialize(new[] { "fabric" }));
        using var response = await Web.GetAsync($"https://api.modrinth.com/v2/project/{project}/version?game_versions={versions}&loaders={loaders}");
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var release = doc.RootElement.EnumerateArray().FirstOrDefault(v => v.GetProperty("version_type").GetString() == "release");
        if (release.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException($"{project} modunun {minecraftVersion} Fabric sürümü bulunamadı. Sürüm seçicisinden 1.21.x veya desteklenen bir 26.x sürümü seç.");
        var file = release.GetProperty("files").EnumerateArray().FirstOrDefault(f => f.TryGetProperty("primary", out var primary) && primary.GetBoolean());
        if (file.ValueKind == JsonValueKind.Undefined) file = release.GetProperty("files")[0];
        var name = file.GetProperty("filename").GetString()!;
        var bytes = await Web.GetByteArrayAsync(file.GetProperty("url").GetString()!);
        if (file.TryGetProperty("hashes", out var hashes) && hashes.TryGetProperty("sha512", out var expected))
        {
            var actual = Convert.ToHexString(SHA512.HashData(bytes)).ToLowerInvariant();
            if (!string.Equals(actual, expected.GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"{name} dosyasının doğrulaması başarısız oldu.");
        }
        return (name, bytes);
    }

    private string? PromptForName()
    {
        var dialog = new Window { Owner = this, Title = "Çevrimdışı profil", Width = 360, Height = 190, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, Background = System.Windows.Media.Brushes.Black };
        var stack = new StackPanel { Margin = new Thickness(20) };
        stack.Children.Add(new TextBlock { Text = "Oyuncu adını yaz", Foreground = System.Windows.Media.Brushes.White, FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 12) });
        var input = new TextBox { Text = "NovaPlayer", Padding = new Thickness(9), MaxLength = 16 };
        stack.Children.Add(input);
        var ok = new Button { Content = "DEVAM ET", Margin = new Thickness(0, 14, 0, 0), HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(16, 8, 16, 8) };
        ok.Click += (_, _) => dialog.DialogResult = true;
        stack.Children.Add(ok);
        dialog.Content = stack;
        return dialog.ShowDialog() == true ? input.Text : null;
    }

    private void RamSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (RamValue is not null) RamValue.Text = $"{(int)e.NewValue} GB";
    }

    private void VersionBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (VersionValue is null || VersionBox.SelectedItem is not string selectedVersion) return;
        VersionValue.Text = selectedVersion;
        if (!_busy)
        {
            var modded = FindInstalledFabricProfile(selectedVersion) is not null;
            StatusText.Text = modded ? $"Hazır · {selectedVersion} · Sohbet kafaları ve tuş göstergesi etkin" : $"Hazır · Seçili sürüm {selectedVersion}";
        }
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _busy = busy;
        if (LaunchButton is null) return;
        LaunchButton.IsEnabled = !busy;
        LoginButton.IsEnabled = !busy;
        ProfilesButton.IsEnabled = !busy;
        OpenModsFolderButton.IsEnabled = !busy;
        VersionBox.IsEnabled = !busy;
        CancelButton.Visibility = busy && _launchCts is not null ? Visibility.Visible : Visibility.Collapsed;
        ProgressBar.IsIndeterminate = busy && _launchCts is null;
        if (status is not null) StatusText.Text = status;
        if (busy) LaunchButton.Content = _gameProcess is not null ? "OYUN KAPATILIYOR…" : "HAZIRLANIYOR…";
        else LaunchButton.Content = _gameProcess is { HasExited: false } ? "■   OYUNU KAPAT" : "▶   OYUNA GİR";
    }

    private static string FriendlyError(Exception ex)
    {
        var message = ex.GetBaseException().Message;
        return message.Length > 170 ? message[..170] + "…" : message;
    }
}




