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
using System.Windows.Media;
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
    private readonly string _selectedVersionPath;
    private readonly string _themePath;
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
    private bool _versionSelectionReady;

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
        ClientVersionText.Text = $"NOVA CLIENT · {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "?"}";
        _updateOwner = updateOwner;
        _updateRepository = updateRepository;
        var novaDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NovaClient");
        Directory.CreateDirectory(novaDirectory);
        _profileStorePath = Path.Combine(novaDirectory, "accounts.json");
        _selectedVersionPath = Path.Combine(novaDirectory, "selected-minecraft-version.txt");
        _themePath = Path.Combine(novaDirectory, "appearance-theme.txt");
        ApplyTheme(LoadTheme());
        _cosmeticsDirectory = Path.Combine(novaDirectory, "cosmetics");
        Directory.CreateDirectory(_cosmeticsDirectory);
        _skinPath = Path.Combine(_cosmeticsDirectory, "skin.png");
        _capePath = Path.Combine(_cosmeticsDirectory, "cape.png");
        _gameDirectory = Path.Combine(novaDirectory, "game");
        Directory.CreateDirectory(_gameDirectory);
        try
        {
            var ramPath = Path.Combine(_gameDirectory, "nova-ram.txt");
            if (File.Exists(ramPath) && int.TryParse(File.ReadAllText(ramPath), out var ram))
                RamSlider.Value = Math.Clamp(ram, (int)RamSlider.Minimum, (int)RamSlider.Maximum);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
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
            var savedVersion = LoadSelectedVersion();
            var selectedVersion = releases.FirstOrDefault(version => string.Equals(version, savedVersion, StringComparison.Ordinal)) ?? releases.FirstOrDefault();
            if (selectedVersion is not null)
            {
                VersionBox.SelectedItem = selectedVersion;
                VersionValue.Text = selectedVersion;
                _versionSelectionReady = true;
                SaveSelectedVersion(selectedVersion);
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

    private string LoadTheme()
    {
        try { return File.Exists(_themePath) ? File.ReadAllText(_themePath).Trim() : "mint"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return "mint"; }
    }

    private void ApplyTheme(string theme)
    {
        var hue = theme switch { "ice" => 205d, "lavender" => 267d, _ => 153d };
        var paletteKeys = Application.Current.Resources.Keys.OfType<string>()
            .Where(key => key.StartsWith("Tone", StringComparison.Ordinal) && key.Length == 10).ToArray();
        foreach (var key in paletteKeys)
        {
            var original = (Color)ColorConverter.ConvertFromString("#" + key.Substring(4))!;
            Application.Current.Resources[key] = new SolidColorBrush(TintColor(original, hue));
        }
        var colors = theme switch
        {
            "ice" => ("#A9DBFF", "#172B43", "#111C30", "#161929"),
            "lavender" => ("#D4B8FF", "#28213F", "#1A192D", "#21182A"),
            _ => ("#B7F2D2", "#17253A", "#111A2A", "#171623")
        };
        static Color ParseColor(string value) => (Color)ColorConverter.ConvertFromString(value)!;
        Resources["AccentBrush"] = new SolidColorBrush(ParseColor(colors.Item1));
        var background = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        background.GradientStops.Add(new GradientStop(ParseColor(colors.Item2), 0));
        background.GradientStops.Add(new GradientStop(ParseColor(colors.Item3), .52));
        background.GradientStops.Add(new GradientStop(ParseColor(colors.Item4), 1));
        Resources["HeroBackgroundBrush"] = background;
    }

    private static Color TintColor(Color color, double hue)
    {
        var source = System.Drawing.Color.FromArgb(color.R, color.G, color.B);
        var saturation = source.GetSaturation();
        var originalHue = source.GetHue();
        if (saturation > .35 && (originalHue < 25 || originalHue > 340)) return color;
        var light = source.GetBrightness();
        var strength = Math.Max(saturation, light < .35 ? .22 : .04);
        var chroma = (1 - Math.Abs(2 * light - 1)) * strength;
        var x = chroma * (1 - Math.Abs(hue / 60 % 2 - 1));
        var m = light - chroma / 2;
        var (r, g, b) = hue < 60 ? (chroma, x, 0d) : hue < 120 ? (x, chroma, 0d) : hue < 180 ? (0d, chroma, x) : hue < 240 ? (0d, x, chroma) : hue < 300 ? (x, 0d, chroma) : (chroma, 0d, x);
        return Color.FromRgb((byte)Math.Clamp((r + m) * 255, 0, 255), (byte)Math.Clamp((g + m) * 255, 0, 255), (byte)Math.Clamp((b + m) * 255, 0, 255));
    }

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        if (ThemeButton.ContextMenu is not { } menu) return;
        menu.PlacementTarget = ThemeButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void ThemeChoice_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string theme }) return;
        ApplyTheme(theme);
        try { File.WriteAllText(_themePath, theme); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { StatusText.Text = "Tema tercihi kaydedilemedi."; }
    }

    private void AppearanceNavButton_Click(object sender, RoutedEventArgs e)
    {
        CloseToolsPage();
        ModsPage.Visibility = Visibility.Collapsed;
        ModsNavButton.Background = Brushes.Transparent;
        BreadcrumbText.Text = "NOVA  /  Skin ve pelerin";
        HomePage.Visibility = Visibility.Collapsed;
        AppearancePage.Visibility = Visibility.Visible;
        HomeNavButton.Background = System.Windows.Media.Brushes.Transparent;
        HomeNavButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(154, 166, 165));
        AppearanceNavButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(23, 34, 31));
        AppearanceNavButton.SetResourceReference(ForegroundProperty, "AccentBrush");
        StatusText.Text = "Karakter görünüm dosyalarını seçebilirsin.";
    }

    private void ChooseSkinButton_Click(object sender, RoutedEventArgs e) => ChooseCosmeticFile(isSkin: true);

    private void ChooseCapeButton_Click(object sender, RoutedEventArgs e) => ChooseCosmeticFile(isSkin: false);

    private void RemoveSkinButton_Click(object sender, RoutedEventArgs e) => RemoveCosmetic(isSkin: true);

    private void RemoveCapeButton_Click(object sender, RoutedEventArgs e) => RemoveCosmetic(isSkin: false);

    private void ChooseCosmeticFile(bool isSkin)
    {
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Title = isSkin ? "Minecraft skin PNG dosyası seç" : "Minecraft pelerin PNG dosyası seç",
            Filter = "PNG görselleri (*.png)|*.png",
            CheckFileExists = true,
            Multiselect = false
        };
        if (picker.ShowDialog(this) != true) return;

        try
        {
            var dimensions = ReadPngDimensions(picker.FileName);
            var valid = isSkin
                ? dimensions.Width >= 64 && dimensions.Width % 64 == 0 && (dimensions.Height == dimensions.Width || dimensions.Height * 2 == dimensions.Width)
                : dimensions.Width >= 64 && dimensions.Width % 64 == 0 && dimensions.Width == dimensions.Height * 2;
            if (!valid)
            {
                StatusText.Text = isSkin
                    ? "Skin PNG ölçüsü 64×64 veya klasik 64×32 olmalı (katları kabul edilir)."
                    : "Pelerin PNG ölçüsü 64×32 olmalı (katları kabul edilir).";
                return;
            }

            var destination = isSkin ? _skinPath : _capePath;
            if (!Path.GetFullPath(picker.FileName).Equals(Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
                File.Copy(picker.FileName, destination, overwrite: true);
            ApplyCosmeticPreview(isSkin, destination);
            if (isSkin)
            {
                SyncOfflineSkinForActiveProfile();
                StatusText.Text = GetCosmeticStatus(isSkin: true);
            }
            else
            {
                SyncOfflineCapeForActiveProfile();
                StatusText.Text = GetCosmeticStatus(isSkin: false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FormatException)
        {
            StatusText.Text = "Görsel yüklenemedi: " + FriendlyError(ex);
        }
    }

    private static (int Width, int Height) ReadPngDimensions(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > 8 * 1024 * 1024) throw new InvalidDataException("PNG dosyası 8 MB sınırını aşamaz.");
        Span<byte> header = stackalloc byte[24];
        stream.ReadExactly(header);
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        if (!header[..8].SequenceEqual(signature) || !header.Slice(12, 4).SequenceEqual("IHDR"u8))
            throw new InvalidDataException("Seçilen dosya geçerli bir PNG değil.");
        var width = BinaryPrimitives.ReadInt32BigEndian(header.Slice(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(header.Slice(20, 4));
        if (width is < 1 or > 2048 || height is < 1 or > 2048)
            throw new InvalidDataException("PNG ölçüsü 2048×2048 sınırını aşamaz.");
        return (width, height);
    }

    private void LoadCosmetics()
    {
        if (File.Exists(_skinPath)) ApplyCosmeticPreview(isSkin: true, _skinPath);
        if (File.Exists(_capePath)) ApplyCosmeticPreview(isSkin: false, _capePath);
    }

    private void SyncOfflineSkinForActiveProfile()
    {
        var playerName = GetActivePlayerName();
        if (playerName is null || !File.Exists(_skinPath)) return;
        var skinDirectory = Path.Combine(_gameDirectory, "cachedImages", "skins");
        Directory.CreateDirectory(skinDirectory);
        var cachedFile = Path.Combine(skinDirectory, playerName + ".png");
        File.Copy(_skinPath, cachedFile, overwrite: true);
        SelectOfflineCosmetic("skins", playerName, cachedFile);
    }

    private void SyncOfflineCapeForActiveProfile()
    {
        var playerName = GetActivePlayerName();
        if (playerName is null || !File.Exists(_capePath)) return;
        var capeDirectory = Path.Combine(_gameDirectory, "cachedImages", "capes");
        Directory.CreateDirectory(capeDirectory);
        var cachedFile = Path.Combine(capeDirectory, playerName + ".png");
        File.Copy(_capePath, cachedFile, overwrite: true);
        SelectOfflineCosmetic("capes", playerName, cachedFile);
    }

    private void SelectOfflineCosmetic(string category, string playerName, string cachedFile)
    {
        var selectedDirectory = Path.Combine(_gameDirectory, "cachedImages", category, "selected");
        Directory.CreateDirectory(selectedDirectory);
        var selectedFile = Path.Combine(selectedDirectory, playerName + ".png");
        File.Copy(cachedFile, selectedFile, overwrite: true);
        File.WriteAllText(Path.Combine(selectedDirectory, "selected.json"), JsonSerializer.Serialize(new
        {
            name = playerName,
            source = Path.GetFileName(cachedFile)
        }));
        EnableOfflineCosmeticProvider(category == "skins");
    }

    private void EnableOfflineCosmeticProvider(bool isSkin)
    {
        if (_gameProcess is { HasExited: false }) return;
        var configPath = Path.Combine(_gameDirectory, "config", "offlineskins-reloaded.json");
        if (!File.Exists(configPath)) return; // Mod defaults enable both cached providers.
        try
        {
            var config = JsonNode.Parse(File.ReadAllText(configPath)) as JsonObject;
            if (config is null) return;
            config[isSkin ? "useCachedSkin" : "useCachedCape"] = true;
            config[isSkin ? "rememberSkin" : "rememberCape"] = true;
            Directory.CreateDirectory(Path.GetDirectoryName(configPath)!);
            File.WriteAllText(configPath, config.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException) { }
    }

    private string GetCosmeticStatus(bool isSkin)
    {
        var kind = isSkin ? "Skin" : "Pelerin";
        if (GetActivePlayerName() is null) return $"{kind} kaydedildi. Profil seçtiğinde otomatik uygulanacak.";
        if (VersionBox.SelectedItem is not string version || !IsOfflineSkinsSupportedVersion(version))
            return $"{kind} kaydedildi. Otomatik görünmesi için desteklenen Fabric sürümlerinden birini seç (1.21.6–1.21.11 veya 26.1–26.3).";
        if (_gameProcess is { HasExited: false }) return $"{kind} kaydedildi. Minecraft'ı kapatıp yeniden açınca otomatik uygulanacak.";
        return $"{kind} seçili profil için kaydedildi; Nova'nın Fabric sürümünde otomatik uygulanacak.";
    }

    private string? GetActivePlayerName()
    {
        var playerName = _session?.Username ?? _activeOfflineProfile;
        return playerName is not null && IsValidProfileName(playerName) ? playerName : null;
    }

    private void ApplyCosmeticPreview(bool isSkin, string path)
    {
        var image = new BitmapImage();
        using (var stream = File.OpenRead(path))
        {
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
        }
        image.Freeze();

        if (isSkin)
        {
            SkinPreview.Source = image;
            SkinPreview.Visibility = Visibility.Visible;
            SkinPlaceholder.Visibility = Visibility.Collapsed;
            SkinFileText.Text = Path.GetFileName(path);
            RemoveSkinButton.IsEnabled = true;
        }
        else
        {
            CapePreview.Source = image;
            CapePreview.Visibility = Visibility.Visible;
            CapePlaceholder.Visibility = Visibility.Collapsed;
            CapeFileText.Text = Path.GetFileName(path);
            RemoveCapeButton.IsEnabled = true;
        }
    }

    private void RemoveCosmetic(bool isSkin)
    {
        var path = isSkin ? _skinPath : _capePath;
        try
        {
            if (File.Exists(path)) File.Delete(path);
            if (isSkin)
            {
                DeleteActiveCachedCosmetic("skins");
                SkinPreview.Source = null;
                SkinPreview.Visibility = Visibility.Collapsed;
                SkinPlaceholder.Visibility = Visibility.Visible;
                SkinFileText.Text = "Skin dosyası seçilmedi";
                RemoveSkinButton.IsEnabled = false;
            }
            else
            {
                DeleteActiveCachedCosmetic("capes");
                CapePreview.Source = null;
                CapePreview.Visibility = Visibility.Collapsed;
                CapePlaceholder.Visibility = Visibility.Visible;
                CapeFileText.Text = "Pelerin dosyası seçilmedi";
                RemoveCapeButton.IsEnabled = false;
            }
            StatusText.Text = isSkin ? "Skin dosyası kaldırıldı." : "Pelerin dosyası kaldırıldı.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = "Dosya kaldırılamadı: " + FriendlyError(ex);
        }
    }

    private void DeleteActiveCachedCosmetic(string category)
    {
        var playerName = GetActivePlayerName();
        if (playerName is null) return;
        var cachedFile = Path.Combine(_gameDirectory, "cachedImages", category, playerName + ".png");
        if (File.Exists(cachedFile)) File.Delete(cachedFile);
        var selectedDirectory = Path.Combine(_gameDirectory, "cachedImages", category, "selected");
        var selectedFile = Path.Combine(selectedDirectory, playerName + ".png");
        var selectedJson = Path.Combine(selectedDirectory, "selected.json");
        if (File.Exists(selectedFile)) File.Delete(selectedFile);
        if (File.Exists(selectedJson))
        {
            try
            {
                var selected = JsonNode.Parse(File.ReadAllText(selectedJson)) as JsonObject;
                if (string.Equals(selected?["name"]?.GetValue<string>(), playerName, StringComparison.OrdinalIgnoreCase))
                    File.Delete(selectedJson);
            }
            catch (JsonException) { }
        }
        if (category == "skins")
        {
            var legacyFile = Path.Combine(_gameDirectory, "config", "offlineskins", playerName + ".png");
            if (File.Exists(legacyFile)) File.Delete(legacyFile);
        }
    }

    private void UnhideMods()
    {
        var modsDirectory = Path.Combine(_gameDirectory, "mods");
        try
        {
            if (!Directory.Exists(modsDirectory)) return;
            foreach (var file in Directory.EnumerateFiles(modsDirectory, "*.jar"))
                File.SetAttributes(file, File.GetAttributes(file) & ~FileAttributes.Hidden);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private void LoadOfflineProfiles()
    {
        try
        {
            if (!File.Exists(_profileStorePath)) return;
            using var document = JsonDocument.Parse(File.ReadAllText(_profileStorePath));
            if (document.RootElement.TryGetProperty("profiles", out var profiles) && profiles.ValueKind == JsonValueKind.Array)
                foreach (var item in profiles.EnumerateArray())
                    if (item.GetString() is string name && IsValidProfileName(name) && !_offlineProfiles.Contains(name, StringComparer.OrdinalIgnoreCase)) _offlineProfiles.Add(name);
            if (document.RootElement.TryGetProperty("activeProfile", out var active) && active.GetString() is string activeName && _offlineProfiles.Contains(activeName, StringComparer.OrdinalIgnoreCase))
                UseOfflineProfile(activeName, updateStatus: false);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { StatusText.Text = "Yerel profiller yüklenemedi."; }
    }

    private void SaveOfflineProfiles()
    {
        try
        {
            File.WriteAllText(_profileStorePath, JsonSerializer.Serialize(new { profiles = _offlineProfiles, activeProfile = _activeOfflineProfile }, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { StatusText.Text = "Profil kaydedilemedi: " + FriendlyError(ex); }
    }

    private static bool IsValidProfileName(string name) => Regex.IsMatch(name, "^[A-Za-z0-9_]{3,16}$");

    private void UseOfflineProfile(string name, bool updateStatus = true)
    {
        _activeOfflineProfile = name;
        _session = MSession.CreateOfflineSession(name);
        SyncOfflineSkinForActiveProfile();
        SyncOfflineCapeForActiveProfile();
        AccountName.Text = name;
        AccountState.Text = "Yerel profil · çevrimdışı";
        ProfileValue.Text = name;
        ProfileHint.Text = "Yerel profil";
        LoginButton.Content = "MICROSOFT HESAP EKLE";
        SaveOfflineProfiles();
        if (updateStatus) StatusText.Text = $"{name} profili seçildi · çevrimdışı oynama hazır.";
    }

    private void ShowOfflineProfileManager()
    {
        var dialog = new Window
        {
            Owner = this, Title = "Nova Client · Yerel profiller", Width = 450, Height = 470,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(8, 12, 15)),
            Foreground = System.Windows.Media.Brushes.White
        };
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock { Text = "YEREL OYUNCU PROFİLLERİ", Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(183, 242, 210)), FontSize = 11, FontWeight = FontWeights.Bold });
        root.Children.Add(new TextBlock { Text = "Birden fazla çevrimdışı profil ekleyip istediğini seçebilirsin. Bunlar Microsoft hesabı değildir; çevrimdışı oyun ve çevrimdışı moda izin veren sunucular içindir.", TextWrapping = TextWrapping.Wrap, Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(150, 164, 160)), Margin = new Thickness(0, 10, 0, 16), LineHeight = 19 });
        var profileRows = new StackPanel();
        var profileList = new ScrollViewer { Height = 205, Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(5, 7, 8)), BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(52, 71, 61)), BorderThickness = new Thickness(1), Padding = new Thickness(6), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = profileRows };
        void RenderProfiles()
        {
            profileRows.Children.Clear();
            if (_offlineProfiles.Count == 0)
            {
                profileRows.Children.Add(new TextBlock { Text = "Henüz profil eklenmedi.", Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(140, 153, 150)), Margin = new Thickness(7, 10, 7, 10) });
                return;
            }
            foreach (var profile in _offlineProfiles.ToArray())
            {
                var selected = string.Equals(profile, _activeOfflineProfile, StringComparison.OrdinalIgnoreCase);
                var row = new Grid { Margin = new Thickness(0, 0, 0, 5) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var name = new TextBlock { Text = profile, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 8, 0), Foreground = System.Windows.Media.Brushes.White };
                var select = new Button { Content = selected ? "SEÇİLDİ" : "SEÇ", Padding = new Thickness(13, 6, 13, 6), Margin = new Thickness(5), IsEnabled = !selected, FontSize = 9 };
                var delete = new Button { Content = "SİL", Padding = new Thickness(11, 6, 11, 6), Margin = new Thickness(3, 5, 5, 5), FontSize = 9, Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(43, 25, 28)), Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 177, 177)), BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(100, 57, 62)) };
                Grid.SetColumn(select, 1);
                Grid.SetColumn(delete, 2);
                row.Children.Add(name);
                row.Children.Add(select);
                row.Children.Add(delete);
                var surface = new Border { Background = new System.Windows.Media.SolidColorBrush(selected ? System.Windows.Media.Color.FromRgb(25, 47, 37) : System.Windows.Media.Color.FromRgb(17, 23, 26)), BorderBrush = new System.Windows.Media.SolidColorBrush(selected ? System.Windows.Media.Color.FromRgb(110, 174, 137) : System.Windows.Media.Color.FromRgb(38, 48, 57)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Child = row };
                select.Click += (_, _) =>
                {
                    UseOfflineProfile(profile);
                    dialog.DialogResult = true;
                };
                delete.Click += (_, _) =>
                {
                    var answer = MessageBox.Show(dialog,
                        $"'{profile}' profilini listeden silmek istiyor musun? Skin ve pelerin dosyaların korunur.",
                        "Profili sil", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (answer != MessageBoxResult.Yes) return;

                    _offlineProfiles.RemoveAll(name => string.Equals(name, profile, StringComparison.OrdinalIgnoreCase));
                    if (selected)
                    {
                        _activeOfflineProfile = null;
                        _session = null;
                        AccountName.Text = "Hesap bağlanmadı";
                        AccountState.Text = "Microsoft hesabı ile giriş yap";
                        ProfileValue.Text = "Çevrimdışı";
                        ProfileHint.Text = "Hesap seç veya ekle";
                        if (_offlineProfiles.FirstOrDefault() is { } nextProfile)
                            UseOfflineProfile(nextProfile, updateStatus: false);
                    }
                    SaveOfflineProfiles();
                    StatusText.Text = $"{profile} profili silindi.";
                    RenderProfiles();
                };
                profileRows.Children.Add(surface);
            }
        }
        RenderProfiles();
        root.Children.Add(profileList);
        root.Children.Add(new TextBlock { Text = "YENİ PROFİL ADI  ·  3–16 HARF, RAKAM VEYA _", Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(140, 153, 150)), FontSize = 9, Margin = new Thickness(0, 17, 0, 6) });
        var input = new TextBox { Padding = new Thickness(10, 8, 10, 8), MaxLength = 16, Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(5, 7, 8)), Foreground = System.Windows.Media.Brushes.White, BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(52, 71, 61)) };
        root.Children.Add(input);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        var add = new Button { Content = "PROFİL EKLE", Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 8, 12, 8) };
        var close = new Button { Content = "KAPAT", Padding = new Thickness(12, 8, 12, 8) };
        void AddProfile()
        {
            var name = input.Text.Trim();
            if (!IsValidProfileName(name)) { MessageBox.Show(dialog, "Profil adı 3–16 karakter olmalı; yalnızca A–Z, 0–9 ve _ kullanılabilir.", "Geçersiz profil adı", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            if (_offlineProfiles.Contains(name, StringComparer.OrdinalIgnoreCase)) { MessageBox.Show(dialog, "Bu profil zaten listede.", "Nova Client", MessageBoxButton.OK, MessageBoxImage.Information); RenderProfiles(); return; }
            _offlineProfiles.Add(name);
            RenderProfiles();
            input.Clear();
            SaveOfflineProfiles();
        }
        add.Click += (_, _) => AddProfile();
        input.KeyDown += (_, args) =>
        {
            if (args.Key != System.Windows.Input.Key.Enter) return;
            args.Handled = true;
            AddProfile();
        };
        close.Click += (_, _) => dialog.DialogResult = false;
        buttons.Children.Add(add); buttons.Children.Add(close); root.Children.Add(buttons);
        dialog.Content = root;
        dialog.ShowDialog();
    }

    private async void LaunchButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (_gameProcess is not null)
        {
            try
            {
                if (!_gameProcess.HasExited) { await CloseGameAsync(); return; }
            }
            catch (InvalidOperationException) { }
            _gameProcess = null;
        }
        var version = VersionBox.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(version))
        {
            StatusText.Text = "Önce internet bağlantısıyla sürüm listesinin yüklenmesini bekle.";
            return;
        }

        if (_session is null)
        {
            MessageBox.Show(this, "Henüz seçili bir hesap veya profil yok. Devam etmek için profil ekle ya da kayıtlı bir profil seç.", "Nova Client · Profil gerekli", MessageBoxButton.OK, MessageBoxImage.Information);
            ShowOfflineProfileManager();
            if (_session is null) return;
        }

        _launchCts = new CancellationTokenSource();
        SetBusy(true, $"Minecraft {version} hazırlanıyor… İlk kurulumda dosyalar indirilecek.");
        ProgressBar.Value = 0;
        try
        {
            CleanupOrphanedManagedMods(version);
            var installedFabricProfile = FindInstalledFabricProfile(version);
            if (installedFabricProfile is null && IsNovaScreenVersion(version))
            {
                StatusText.Text = $"Nova ekranı ilk kez hazırlanıyor · Minecraft {version} için modlar indiriliyor…";
                await InstallNovaModsCoreAsync(version);
                installedFabricProfile = FindInstalledFabricProfile(version);
            }
            var launchVersion = FindBrowserFabricProfile(version) ?? installedFabricProfile ?? version;
            SyncOfflineSkinForActiveProfile();
            SyncOfflineCapeForActiveProfile();
            var options = new MLaunchOption { Session = _session, MaximumRamMb = (int)RamSlider.Value * 1024 };
            var fileProgress = new Progress<InstallerProgressChangedEventArgs>(args =>
            {
                StatusText.Text = $"{args.Name} · {args.ProgressedTasks}/{args.TotalTasks}";
                ProgressBar.IsIndeterminate = false;
                if (args.TotalTasks > 0) ProgressBar.Value = args.ProgressedTasks * 100d / args.TotalTasks;
            });
            var byteProgress = new Progress<ByteProgress>(args =>
            {
                ProgressBar.IsIndeterminate = false;
                if (args.TotalBytes > 0) ProgressBar.Value = args.ToRatio() * 100d;
            });
            var process = await _launcher.InstallAndBuildProcessAsync(launchVersion, options, fileProgress, byteProgress, _launchCts.Token);
            var diagnostics = new GameLaunchDiagnostics(_gameDirectory);
            process.StartInfo.UseShellExecute = false;
            process.StartInfo.RedirectStandardOutput = true;
            process.StartInfo.RedirectStandardError = true;
            process.OutputDataReceived += (_, args) => diagnostics.Observe(args.Data);
            process.ErrorDataReceived += (_, args) => diagnostics.Observe(args.Data);
            process.EnableRaisingEvents = true;
            process.Exited += (_, _) => Dispatcher.BeginInvoke(new Action(async () =>
            {
                if (!ReferenceEquals(_gameProcess, process)) return;
                _gameProcess = null;
                SyncOfflineSkinForActiveProfile();
                SyncOfflineCapeForActiveProfile();
                _ = _discordPresence.ClearAsync();
                if (!_busy)
                {
                    LaunchButton.Content = "▶   OYUNA GİR";
                    var exitCode = process.ExitCode;
                    if (exitCode == 0) StatusText.Text = "Minecraft kapandı.";
                    else
                    {
                        SetBusy(true, "Minecraft kayıtları inceleniyor…");
                        try
                        {
                            await Task.Run(() => process.WaitForExit());
                            await HandleGameFailureAsync(diagnostics, version, exitCode);
                        }
                        finally { SetBusy(false); }
                    }
                }
            }));
            _gameProcess = process;
            try
            {
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }
            catch { _gameProcess = null; throw; }
            _ = MaintainDiscordPresenceAsync(process, version, _session.Username ?? "Oyuncu");
            _ = ApplyNovaIconToGameAsync(process);
            StatusText.Text = $"Minecraft {version} başlatıldı. Keyifli oyunlar!";
            ProgressBar.Value = 100;
        }
        catch (OperationCanceledException) { StatusText.Text = "İndirme/başlatma iptal edildi."; }
        catch (Exception ex) { StatusText.Text = "Oyun başlatılamadı: " + FriendlyError(ex); }
        finally
        {
            _launchCts?.Dispose();
            _launchCts = null;
            SetBusy(false);
        }
    }

    private async Task HandleGameFailureAsync(GameLaunchDiagnostics diagnostics, string version, int exitCode)
    {
        diagnostics.ReadFreshLog();
        var missing = diagnostics.Missing;
        if (missing.Length > 0)
        {
            SetBusy(true, "Eksik Fabric bağımlılıkları kontrol ediliyor…");
            var installed = new List<string>();
            try
            {
                var mods = Path.Combine(_gameDirectory, "mods");
                Directory.CreateDirectory(mods);
                foreach (var id in missing)
                {
                    var file = await DownloadModrinthFileAsync(GameLaunchDiagnostics.Dependencies[id], version);
                    if (Path.GetFileName(file.Name) != file.Name || !file.Name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Geçersiz mod dosyası adı.");
                    var destination = Path.Combine(mods, file.Name);
                    if (!File.Exists(destination))
                    {
                        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write);
                        await output.WriteAsync(file.Bytes);
                        installed.Add(id);
                    }
                }
                StatusText.Text = installed.Count > 0
                    ? $"Eksik bağımlılıklar kuruldu ({string.Join(", ", installed)}). Oyuna tekrar gir."
                    : $"Eksik bağımlılık zaten mevcut görünüyor. Mod sürümlerini kontrol et. Çıkış kodu {exitCode}.";
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Bağımlılık onarımı tamamlanamadı · {FriendlyError(ex)}";
            }
            finally { SetBusy(false); }
            return;
        }
        if (diagnostics.HasNormalStop && !diagnostics.HasMemoryError && !diagnostics.HasVersionError)
        {
            StatusText.Text = $"Minecraft kapanış kaydı bıraktı (kod {exitCode}). Günlükte kesin bir çökme nedeni görünmüyor.";
            return;
        }
        var hint = diagnostics.HasMemoryError ? "Bellek yetersiz. RAM ayarını kontrol et."
            : diagnostics.HasVersionError ? "Mod sürümleri uyumsuz olabilir. Seçili Minecraft ve Fabric sürümünü kontrol et."
            : diagnostics.HasAuthWarning ? "Günlükte oturum uyarısı var. Kapanmanın nedeni olduğu doğrulanamadı."
            : "Kesin neden bulunamadı. logs/latest.log ve varsa crash-reports dosyasını kontrol et.";
        StatusText.Text = $"Minecraft kapandı (kod {exitCode}). {hint}";
    }

    private async Task MaintainDiscordPresenceAsync(System.Diagnostics.Process gameProcess, string version, string playerName)
    {
        try
        {
            while (!gameProcess.HasExited)
            {
                await _discordPresence.SetMinecraftAsync(Environment.ProcessId, version, playerName);
                await Task.Delay(TimeSpan.FromSeconds(6));
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or ObjectDisposedException) { }
        finally { await _discordPresence.ClearAsync(); }
    }

    private async Task CloseGameAsync()
    {
        var process = _gameProcess;
        if (process is null) return;
        SetBusy(true, "Minecraft kapatılıyor…");
        LaunchButton.Content = "OYUN KAPATILIYOR…";
        try
        {
            if (!process.HasExited)
            {
                if (!process.CloseMainWindow())
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync();
                }
                else
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                    try { await process.WaitForExitAsync(timeout.Token); }
                    catch (OperationCanceledException)
                    {
                        if (!process.HasExited) process.Kill(entireProcessTree: true);
                        await process.WaitForExitAsync();
                    }
                }
            }
            _gameProcess = null;
            await _discordPresence.ClearAsync();
            StatusText.Text = "Minecraft kapatıldı.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.NotSupportedException)
        {
            StatusText.Text = "Minecraft kapatılamadı: " + FriendlyError(ex);
        }
        finally { SetBusy(false); }
    }

    private async Task ApplyNovaIconToGameAsync(System.Diagnostics.Process process)
    {
        try
        {
            var iconPath = Path.Combine(Path.GetDirectoryName(_gameDirectory)!, "nova.ico");
            if (!File.Exists(iconPath))
            {
                using var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("NovaClient.Assets.nova.ico");
                if (resource is null) return;
                await using var output = File.Create(iconPath);
                await resource.CopyToAsync(output);
            }
            _gameIconHandle = LoadIconFromFile(IntPtr.Zero, iconPath, 1, 0, 0, 0x10 | 0x40);
            if (_gameIconHandle == IntPtr.Zero) return;

            for (var attempt = 0; attempt < 40; attempt++)
            {
                if (process.HasExited) return;
                var window = process.MainWindowHandle;
                if (window != IntPtr.Zero)
                {
                    SendWindowMessage(window, 0x80, new IntPtr(1), _gameIconHandle);
                    SendWindowMessage(window, 0x80, IntPtr.Zero, _gameIconHandle);
                    return;
                }
                await Task.Delay(500);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    private void MinimizeWindowButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeWindowButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void MainWindow_StateChanged(object? sender, EventArgs e) => MaximizeWindowButton.Content = WindowState == WindowState.Maximized ? "❐" : "□";

    private void CloseWindowButton_Click(object sender, RoutedEventArgs e) => Close();

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        _launchCts?.Cancel();
        StatusText.Text = "İşlem iptal ediliyor…";
    }

    private void HomeNavButton_Click(object sender, RoutedEventArgs e)
    {
        CloseToolsPage();
        ModsPage.Visibility = Visibility.Collapsed;
        ModsNavButton.Background = Brushes.Transparent;
        BreadcrumbText.Text = "NOVA  /  Ana sayfa";
        HomePage.Visibility = Visibility.Visible;
        AppearancePage.Visibility = Visibility.Collapsed;
        HomeNavButton.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(23, 34, 31));
        HomeNavButton.SetResourceReference(ForegroundProperty, "AccentBrush");
        AppearanceNavButton.Background = System.Windows.Media.Brushes.Transparent;
        AppearanceNavButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(154, 166, 165));
        StatusText.Text = VersionBox.SelectedItem is string version ? $"Ana sayfa · {version} seçili" : "Ana sayfa · Sürüm seçebilirsin";
    }

    private void VersionsNavButton_Click(object sender, RoutedEventArgs e)
    {
        CloseToolsPage();
        ModsPage.Visibility = Visibility.Collapsed;
        ModsNavButton.Background = Brushes.Transparent;
        HomePage.Visibility = Visibility.Visible;
        AppearancePage.Visibility = Visibility.Collapsed;
        BreadcrumbText.Text = "NOVA  /  Sürümler";
        HomeNavButton.Background = System.Windows.Media.Brushes.Transparent;
        HomeNavButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(154, 166, 165));
        AppearanceNavButton.Background = System.Windows.Media.Brushes.Transparent;
        AppearanceNavButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(154, 166, 165));
        VersionBox.IsDropDownOpen = true;
        VersionBox.Focus();
    }

    private static bool IsNovaScreenVersion(string version) =>
        version.StartsWith("1.21.", StringComparison.OrdinalIgnoreCase) ||
        version is "1.21" or "26.1" or "26.1.1" or "26.1.2" or "26.2" or "26.3";

    private async Task InstallNovaModsCoreAsync(string minecraftVersion)
    {
        var loadersJson = await Web.GetStringAsync($"https://meta.fabricmc.net/v2/versions/loader/{Uri.EscapeDataString(minecraftVersion)}");
        using var loadersDoc = JsonDocument.Parse(loadersJson);
        var stableLoader = loadersDoc.RootElement.EnumerateArray()
            .FirstOrDefault(item => item.TryGetProperty("loader", out var loader) && loader.TryGetProperty("stable", out var stable) && stable.GetBoolean());
        if (stableLoader.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException($"Fabric, Minecraft {minecraftVersion} için uyumlu bir sürüm vermedi.");
        var loaderVersion = stableLoader.GetProperty("loader").GetProperty("version").GetString();
        var profileJson = await Web.GetStringAsync($"https://meta.fabricmc.net/v2/versions/loader/{Uri.EscapeDataString(minecraftVersion)}/{Uri.EscapeDataString(loaderVersion!)}/profile/json");
        using var profileDoc = JsonDocument.Parse(profileJson);
        var profileId = profileDoc.RootElement.GetProperty("id").GetString()!;

        var downloads = new List<(string Name, byte[] Bytes)>();
        // YACL is also required by some third-party Fabric mods (for example Health Indicators).
        // Keep it in Nova's managed set so cleanup never removes a manually supplied copy without
        // replacing it with the matching version for the selected Minecraft version.
        var modSlugs = new List<string> { "fabric-api", "collective", "simple-menu", "yacl" };
        if (IsOfflineSkinsSupportedVersion(minecraftVersion))
            modSlugs.AddRange(new[] { "offlineskins-reloaded", "placeholder-api", "modmenu" });
        foreach (var slug in modSlugs)
        {
            downloads.Add(await DownloadModrinthFileAsync(slug, minecraftVersion));
            StatusText.Text = $"Nova kurulumu · {slug} indiriliyor · {downloads.Count}/{modSlugs.Count}";
        }
        var modDir = Path.Combine(_gameDirectory, "mods");
        Directory.CreateDirectory(modDir);
        var currentModNames = downloads.Select(file => file.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var managedPrefixes = new[] { "fabric-api-", "keycps-", "collective-", "simplemenu-", "simple-menu-", "chat_heads-", "chat-heads-", "nova-gameplay-", "offlineskins-", "offline-skins-", "offlineskins-reloaded-", "yet_another_config_lib_v3-", "yacl-", "placeholder-api-", "modmenu-" };
        foreach (var oldMod in Directory.EnumerateFiles(modDir, "*.jar"))
        {
            var oldName = Path.GetFileName(oldMod);
            if (!currentModNames.Contains(oldName) && managedPrefixes.Any(prefix => oldName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                File.Delete(oldMod);
        }
        foreach (var oldMenuMod in Directory.EnumerateFiles(modDir, "*.jar")
                     .Where(file => Path.GetFileName(file).StartsWith("juxtui", StringComparison.OrdinalIgnoreCase)))
            File.Delete(oldMenuMod);
        var excludedMods = LoadExcludedMods();
        foreach (var file in downloads)
        {
            if (excludedMods.Contains(file.Name)) continue;
            var modPath = Path.Combine(modDir, file.Name);
            if (File.Exists(modPath))
                File.SetAttributes(modPath, File.GetAttributes(modPath) & ~FileAttributes.Hidden);
            await File.WriteAllBytesAsync(modPath, file.Bytes);
            File.SetAttributes(modPath, File.GetAttributes(modPath) & ~FileAttributes.Hidden);
        }

        var profileFolder = Path.Combine(_gameDirectory, "versions", profileId);
        Directory.CreateDirectory(profileFolder);
        await File.WriteAllTextAsync(Path.Combine(profileFolder, profileId + ".json"), profileJson, Encoding.UTF8);
        var modState = new { minecraftVersion, profileId, files = downloads.Select(file => file.Name).ToArray() };
        await File.WriteAllTextAsync(Path.Combine(_gameDirectory, "nova-mods.json"), JsonSerializer.Serialize(modState, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);

        await _launcher.InstallAsync(minecraftVersion);
        await _launcher.InstallAsync(profileId);
        StatusText.Text = $"Nova modları hazır · Fabric {loaderVersion} · {minecraftVersion}{(IsOfflineSkinsSupportedVersion(minecraftVersion) ? " · çevrimdışı skin desteği açık" : "")}.";
    }

    private string? FindInstalledFabricProfile(string minecraftVersion)
    {
        var statePath = Path.Combine(_gameDirectory, "nova-mods.json");
        try
        {
            if (!File.Exists(statePath)) return null;
            using var state = JsonDocument.Parse(File.ReadAllText(statePath));
            var root = state.RootElement;
            if (!string.Equals(root.GetProperty("minecraftVersion").GetString(), minecraftVersion, StringComparison.OrdinalIgnoreCase)) return null;
            var mods = Path.Combine(_gameDirectory, "mods");
            var files = root.GetProperty("files").EnumerateArray().Select(file => file.GetString()!).ToArray();
            var excludedMods = LoadExcludedMods();
            foreach (var file in files)
                if (!excludedMods.Contains(file) && !File.Exists(Path.Combine(mods, file))) return null;
            if (IsNovaScreenVersion(minecraftVersion) &&
                !files.Any(IsYaclModFile)) return null;
            if (IsOfflineSkinsSupportedVersion(minecraftVersion) &&
                !files.Any(file => file.StartsWith("offlineskins-reloaded-", StringComparison.OrdinalIgnoreCase))) return null;
            var profileId = root.GetProperty("profileId").GetString();
            return profileId is not null && File.Exists(Path.Combine(_gameDirectory, "versions", profileId, profileId + ".json")) ? profileId : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or KeyNotFoundException or UnauthorizedAccessException) { return null; }

    }

    private void CleanupOrphanedManagedMods(string minecraftVersion)
    {
        var statePath = Path.Combine(_gameDirectory, "nova-mods.json");
        var modsDirectory = Path.Combine(_gameDirectory, "mods");
        try
        {
            if (!Directory.Exists(modsDirectory)) return;
            foreach (var oldHud in Directory.EnumerateFiles(modsDirectory, "nova-gameplay-*.jar"))
                File.Delete(oldHud);
            if (!File.Exists(statePath)) return;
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
        if (IsLoaded && _gameDirectory is not null)
        {
            try { File.WriteAllText(Path.Combine(_gameDirectory, "nova-ram.txt"), ((int)e.NewValue).ToString()); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private void VersionBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (VersionValue is null || VersionBox.SelectedItem is not string selectedVersion) return;
        VersionValue.Text = selectedVersion;
        if (_versionSelectionReady) SaveSelectedVersion(selectedVersion);
        if (!_busy)
        {
            var modded = FindInstalledFabricProfile(selectedVersion) is not null;
            StatusText.Text = modded ? $"Hazır · {selectedVersion} · Fabric modları etkin" : $"Hazır · Seçili sürüm {selectedVersion}";
        }
    }

    private string? LoadSelectedVersion()
    {
        try { return File.Exists(_selectedVersionPath) ? File.ReadAllText(_selectedVersionPath).Trim() : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private void SaveSelectedVersion(string version)
    {
        try { File.WriteAllText(_selectedVersionPath, version); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = "Seçilen sürüm kaydedilemedi.";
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



