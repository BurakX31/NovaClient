using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NovaLauncher;

public partial class MainWindow
{
    public sealed class ModCard
    {
        public string Name { get; init; } = "";
        public string Description { get; init; } = "";
        public string ProjectId { get; init; } = "";
        public string FileName { get; init; } = "";
        public ImageSource? Icon { get; set; }
    }

    private int _modOffset;
    private int _modTotal;
    private string _modQuery = "";
    private string _modGameVersion = "";
    private bool _modOperation;

    private async void ModsNavButton_Click(object sender, RoutedEventArgs e)
    {
        CloseToolsPage();
        HomePage.Visibility = Visibility.Collapsed;
        AppearancePage.Visibility = Visibility.Collapsed;
        ModsPage.Visibility = Visibility.Visible;
        BreadcrumbText.Text = "NOVA  /  Modlar";
        HomeNavButton.Background = Brushes.Transparent;
        AppearanceNavButton.Background = Brushes.Transparent;
        ModsNavButton.SetResourceReference(BackgroundProperty, "Tone17251F");
        ModsVersionText.Text = $"Fabric · Minecraft {VersionBox.SelectedItem ?? "seçilmedi"}";
        ShowDiscoverMods();
        await RefreshInstalledModsAsync();
        if (ModResultsList.ItemsSource is null) await SearchModsAsync(false);
    }

    private static BitmapImage? DecodeModIcon(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.DecodePixelWidth = 80;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException) { return null; }
    }

    private async Task<ImageSource?> FetchModIconAsync(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https") return null;
        try { return DecodeModIcon(await Web.GetByteArrayAsync(uri)); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException) { return null; }
    }

    private Task RefreshInstalledModsAsync()
    {
        var cards = new List<ModCard>();
        var dir = Path.Combine(_gameDirectory, "mods");
        if (Directory.Exists(dir))
        foreach (var path in Directory.EnumerateFiles(dir, "*.jar").OrderBy(Path.GetFileName))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            var description = Path.GetFileName(path);
            ImageSource? icon = null;
            try
            {
                using var zip = ZipFile.OpenRead(path);
                var metadata = zip.GetEntry("fabric.mod.json");
                if (metadata is not null)
                {
                    using var stream = metadata.Open();
                    using var json = JsonDocument.Parse(stream);
                    var root = json.RootElement;
                    if (root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String) name = n.GetString() ?? name;
                    if (root.TryGetProperty("description", out var d) && d.ValueKind == JsonValueKind.String) description = d.GetString() ?? description;
                    if (root.TryGetProperty("icon", out var i))
                    {
                        var iconPath = i.ValueKind == JsonValueKind.String ? i.GetString() :
                            i.ValueKind == JsonValueKind.Object ? i.EnumerateObject().LastOrDefault().Value.ToString() : null;
                        var entry = iconPath is null ? null : zip.GetEntry(iconPath.TrimStart('/'));
                        if (entry is not null && entry.Length < 5_000_000)
                        {
                            using var input = entry.Open();
                            using var buffer = new MemoryStream();
                            input.CopyTo(buffer);
                            icon = DecodeModIcon(buffer.ToArray());
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException) { }
            cards.Add(new ModCard { Name = name, Description = description, Icon = icon, FileName = Path.GetFileName(path) });
        }
        InstalledModsList.ItemsSource = cards.Count > 0 ? cards : new[] { new ModCard { Name = "Henüz yüklü mod yok." } };
        return Task.CompletedTask;
    }

    private async void RefreshMods_Click(object sender, RoutedEventArgs e) => await RefreshInstalledModsAsync();
    private void DiscoverTab_Click(object sender, RoutedEventArgs e)
        => ShowDiscoverMods();

    private void ShowDiscoverMods()
    {
        DiscoverModsPanel.Visibility = Visibility.Visible;
        InstalledModsPanel.Visibility = Visibility.Collapsed;
        DiscoverTabButton.SetResourceReference(BackgroundProperty, "AccentBrush");
        DiscoverTabButton.Foreground = Brushes.Black;
        InstalledTabButton.ClearValue(BackgroundProperty);
        InstalledTabButton.ClearValue(ForegroundProperty);
    }
    private async void InstalledTab_Click(object sender, RoutedEventArgs e)
    {
        DiscoverModsPanel.Visibility = Visibility.Collapsed;
        InstalledModsPanel.Visibility = Visibility.Visible;
        InstalledTabButton.SetResourceReference(BackgroundProperty, "AccentBrush");
        InstalledTabButton.Foreground = Brushes.Black;
        DiscoverTabButton.ClearValue(BackgroundProperty);
        DiscoverTabButton.ClearValue(ForegroundProperty);
        await RefreshInstalledModsAsync();
    }

    private string ExcludedModsPath => Path.Combine(_gameDirectory, "excluded-mods.json");
    private HashSet<string> LoadExcludedMods()
    {
        if (!File.Exists(ExcludedModsPath)) return new(StringComparer.OrdinalIgnoreCase);
        return new HashSet<string>(JsonSerializer.Deserialize<string[]>(File.ReadAllText(ExcludedModsPath)) ?? [], StringComparer.OrdinalIgnoreCase);
    }
    private void SaveExcludedMods(HashSet<string> names) =>
        File.WriteAllText(ExcludedModsPath, JsonSerializer.Serialize(names));

    private async void RemoveInstalledMod_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ModCard card } || string.IsNullOrEmpty(card.FileName)) return;
        try
        {
            var excluded = LoadExcludedMods();
            var source = Path.Combine(_gameDirectory, "mods", card.FileName);
            var backup = Path.Combine(_gameDirectory, "removed-mods");
            Directory.CreateDirectory(backup);
            File.Move(source, Path.Combine(backup, Guid.NewGuid().ToString("N") + "-" + card.FileName));
            excluded.Add(card.FileName);
            SaveExcludedMods(excluded);
            await RefreshInstalledModsAsync();
            InstalledModStatus.Text = $"{card.Name} kaldırıldı. Dosya removed-mods klasöründe saklanıyor.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { InstalledModStatus.Text = "Mod kaldırılamadı. Minecraft açıksa önce kapat. " + FriendlyError(ex); }
    }
    private async void SearchMods_Click(object sender, RoutedEventArgs e) => await SearchModsAsync(false);
    private async void MoreMods_Click(object sender, RoutedEventArgs e) => await SearchModsAsync(true);
    private async void ModSearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) await SearchModsAsync(false);
    }

    private async Task SearchModsAsync(bool append)
    {
        if (_modOperation) return;
        if (VersionBox.SelectedItem is not string version)
        {
            ModSearchStatus.Text = "Önce ana sayfadan Minecraft sürümü seç.";
            return;
        }
        _modOperation = true;
        try
        {
            if (!append)
            {
                _modOffset = 0;
                _modQuery = ModSearchBox.Text.Trim();
                _modGameVersion = version;
                ModResultsList.ItemsSource = null;
            }
            ModSearchStatus.Text = "Modrinth aranıyor…";
            var facets = JsonSerializer.Serialize(new[] { new[] { "project_type:mod" }, new[] { "categories:fabric" }, new[] { "versions:" + _modGameVersion } });
            var url = $"https://api.modrinth.com/v2/search?query={Uri.EscapeDataString(_modQuery)}&facets={Uri.EscapeDataString(facets)}&limit=20&offset={_modOffset}";
            using var doc = JsonDocument.Parse(await Web.GetStringAsync(url));
            _modTotal = doc.RootElement.GetProperty("total_hits").GetInt32();
            var cards = append && ModResultsList.ItemsSource is List<ModCard> previous ? new List<ModCard>(previous) : new List<ModCard>();
            var hits = doc.RootElement.GetProperty("hits").EnumerateArray().ToArray();
            var next = await Task.WhenAll(hits.Select(async hit => new ModCard
            {
                Name = hit.GetProperty("title").GetString() ?? "",
                Description = hit.GetProperty("description").GetString() ?? "",
                ProjectId = hit.GetProperty("project_id").GetString() ?? "",
                Icon = await FetchModIconAsync(hit.TryGetProperty("icon_url", out var icon) && icon.ValueKind == JsonValueKind.String ? icon.GetString() : null)
            }));
            cards.AddRange(next);
            ModResultsList.ItemsSource = cards;
            _modOffset += hits.Length;
            MoreModsButton.Visibility = _modOffset < _modTotal && hits.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            ModSearchStatus.Text = $"{_modTotal} sonuç · {_modGameVersion} Fabric · {cards.Count} gösteriliyor";
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        { ModSearchStatus.Text = "Modrinth araması başarısız. Bağlantını kontrol edip tekrar dene."; }
        finally { _modOperation = false; }
    }

    private async void InstallMod_Click(object sender, RoutedEventArgs e)
    {
        if (_modOperation || sender is not Button { Tag: ModCard mod } || VersionBox.SelectedItem is not string version) return;
        if (version != _modGameVersion) { ModSearchStatus.Text = "Sürüm değişti. Modları yeniden ara."; return; }
        _modOperation = true;
        try
        {
            ModSearchStatus.Text = $"{mod.Name} ve gerekli bağımlılıkları indiriliyor…";
            var files = new List<(string Name, byte[] Bytes)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await CollectModFilesAsync(mod.ProjectId, null, version, seen, files);
            var profileId = await EnsureBrowserFabricProfileAsync(version);
            var dir = Path.Combine(_gameDirectory, "mods");
            Directory.CreateDirectory(dir);
            var excluded = LoadExcludedMods();
            foreach (var file in files)
            {
                excluded.Remove(file.Name);
                var destination = Path.Combine(dir, file.Name);
                if (!File.Exists(destination)) await File.WriteAllBytesAsync(destination, file.Bytes);
            }
            SaveExcludedMods(excluded);
            await File.WriteAllTextAsync(Path.Combine(_gameDirectory, "mod-browser-profile.json"),
                JsonSerializer.Serialize(new { minecraftVersion = version, profileId }));
            await RefreshInstalledModsAsync();
            ModSearchStatus.Text = $"{mod.Name} hazır. Fabric profiliyle oyunu yeniden başlat.";
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or InvalidOperationException or TaskCanceledException or UnauthorizedAccessException)
        { ModSearchStatus.Text = "Mod eklenemedi · " + FriendlyError(ex); }
        finally { _modOperation = false; }
    }

    private async Task<string> EnsureBrowserFabricProfileAsync(string version)
    {
        var loaders = JsonDocument.Parse(await Web.GetStringAsync($"https://meta.fabricmc.net/v2/versions/loader/{Uri.EscapeDataString(version)}"));
        using (loaders)
        {
            var loader = loaders.RootElement.EnumerateArray().FirstOrDefault(x => x.GetProperty("loader").GetProperty("stable").GetBoolean());
            if (loader.ValueKind == JsonValueKind.Undefined) throw new InvalidOperationException("Bu sürüm için Fabric bulunamadı.");
            var loaderVersion = loader.GetProperty("loader").GetProperty("version").GetString();
            var json = await Web.GetStringAsync($"https://meta.fabricmc.net/v2/versions/loader/{Uri.EscapeDataString(version)}/{Uri.EscapeDataString(loaderVersion!)}/profile/json");
            using var profile = JsonDocument.Parse(json);
            var id = profile.RootElement.GetProperty("id").GetString()!;
            var directory = Path.Combine(_gameDirectory, "versions", id);
            Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(Path.Combine(directory, id + ".json"), json);
            await _launcher.InstallAsync(id);
            return id;
        }
    }

    private string? FindBrowserFabricProfile(string version)
    {
        try
        {
            var path = Path.Combine(_gameDirectory, "mod-browser-profile.json");
            if (!File.Exists(path)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            var id = root.GetProperty("profileId").GetString();
            return root.GetProperty("minecraftVersion").GetString() == version && id is not null &&
                File.Exists(Path.Combine(_gameDirectory, "versions", id, id + ".json")) ? id : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or UnauthorizedAccessException) { return null; }
    }

    private async Task CollectModFilesAsync(string project, string? versionId, string gameVersion, HashSet<string> seen, List<(string Name, byte[] Bytes)> files)
    {
        if (!seen.Add(project)) return;
        if (seen.Count > 40) throw new InvalidOperationException("Çok fazla bağımlılık var.");
        JsonElement release;
        using var doc = JsonDocument.Parse(await Web.GetStringAsync(versionId is null
            ? $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(project)}/version?game_versions={Uri.EscapeDataString(JsonSerializer.Serialize(new[] { gameVersion }))}&loaders=%5B%22fabric%22%5D&include_changelog=false"
            : $"https://api.modrinth.com/v2/version/{Uri.EscapeDataString(versionId)}"));
        if (versionId is null)
            release = doc.RootElement.EnumerateArray().FirstOrDefault(v => v.GetProperty("version_type").GetString() == "release");
        else release = doc.RootElement;
        if (release.ValueKind == JsonValueKind.Undefined ||
            !release.GetProperty("game_versions").EnumerateArray().Any(v => v.GetString() == gameVersion) ||
            !release.GetProperty("loaders").EnumerateArray().Any(v => v.GetString() == "fabric"))
            throw new InvalidOperationException("Seçili sürüm için uyumlu Fabric sürümü bulunamadı.");
        var entries = release.GetProperty("files").EnumerateArray().ToArray();
        var file = entries.FirstOrDefault(f => f.TryGetProperty("primary", out var p) && p.GetBoolean());
        if (file.ValueKind == JsonValueKind.Undefined) file = entries[0];
        var name = file.GetProperty("filename").GetString() ?? "";
        if (Path.GetFileName(name) != name || !name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Geçersiz mod dosyası.");
        var url = new Uri(file.GetProperty("url").GetString()!);
        if (url.Scheme != "https" || url.Host != "cdn.modrinth.com") throw new InvalidDataException("Geçersiz indirme adresi.");
        var bytes = await Web.GetByteArrayAsync(url);
        var hash = file.GetProperty("hashes").GetProperty("sha512").GetString();
        if (!string.Equals(Convert.ToHexString(SHA512.HashData(bytes)), hash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Dosya doğrulaması başarısız.");
        files.Add((name, bytes));
        foreach (var dependency in release.GetProperty("dependencies").EnumerateArray())
        {
            if (dependency.GetProperty("dependency_type").GetString() != "required") continue;
            var id = dependency.TryGetProperty("project_id", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
            var v = dependency.TryGetProperty("version_id", out var vi) && vi.ValueKind == JsonValueKind.String ? vi.GetString() : null;
            if (id is not null) await CollectModFilesAsync(id, v, gameVersion, seen, files);
        }
    }
}
