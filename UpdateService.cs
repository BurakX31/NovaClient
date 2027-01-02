using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace NovaLauncher;

internal static class UpdateService
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("NovaLauncher-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static async Task<bool> CheckAndStartAsync(string owner, string repository, Action<string, int?> progress)
    {
        if (string.IsNullOrWhiteSpace(owner) || owner == "OWNER_PLACEHOLDER") return false;
        var processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath) || !IsLauncherFile(processPath)) return false;

        try
        {
            using var response = await Http.GetAsync($"https://api.github.com/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repository)}/releases/latest");
            if (!response.IsSuccessStatusCode) return false;
            await using var stream = await response.Content.ReadAsStreamAsync();
            using var release = await JsonDocument.ParseAsync(stream);
            var root = release.RootElement;
            var tag = root.GetProperty("tag_name").GetString();
            if (!TryParseVersion(tag, out var latest)) return false;
            var current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
            if (latest <= current) return false;

            if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return false;
            var asset = assets.EnumerateArray().FirstOrDefault(a => string.Equals(a.GetProperty("name").GetString(), "NovaLauncher.exe", StringComparison.OrdinalIgnoreCase));
            if (asset.ValueKind != JsonValueKind.Object)
                asset = assets.EnumerateArray().FirstOrDefault(a => string.Equals(a.GetProperty("name").GetString(), "NovaClient.exe", StringComparison.OrdinalIgnoreCase));
            if (asset.ValueKind != JsonValueKind.Object) return false;
            var url = asset.GetProperty("browser_download_url").GetString();
            var digest = asset.TryGetProperty("digest", out var digestValue) ? digestValue.GetString() : null;
            if (string.IsNullOrWhiteSpace(url)) return false;

            progress($"Nova Launcher {latest} güncellemesi indiriliyor…", null);
            using var download = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            download.EnsureSuccessStatusCode();
            var updateDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NovaLauncher", "updates");
            Directory.CreateDirectory(updateDirectory);
            var candidate = Path.Combine(updateDirectory, $"NovaLauncher-{latest}.exe");
            var totalBytes = download.Content.Headers.ContentLength;
            long receivedBytes = 0;
            var buffer = new byte[81920];
            await using (var input = await download.Content.ReadAsStreamAsync())
            await using (var output = new FileStream(candidate, FileMode.Create, FileAccess.Write, FileShare.None, buffer.Length, useAsync: true))
            {
                int read;
                while ((read = await input.ReadAsync(buffer)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read));
                    receivedBytes += read;
                    var percent = totalBytes is > 0 ? (int)Math.Clamp(receivedBytes * 100L / totalBytes.Value, 0, 100) : (int?)null;
                    progress(percent is int value ? $"Nova Launcher {latest} güncellemesi indiriliyor…" : "Nova Launcher güncellemesi indiriliyor…", percent);
                }
            }

            if (!string.IsNullOrWhiteSpace(digest))
            {
                var expected = digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest[7..] : digest;
                await using var file = File.OpenRead(candidate);
                var actual = Convert.ToHexString(await SHA256.HashDataAsync(file));
                if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(candidate);
                    throw new InvalidDataException("İndirilen güncellemenin SHA-256 doğrulaması başarısız oldu.");
                }
            }
            else throw new InvalidDataException("GitHub sürümünde dosya doğrulama bilgisi bulunamadı; güncelleme güvenlik için uygulanmadı.");

            var parent = Process.GetCurrentProcess();
            var start = new ProcessStartInfo(candidate) { UseShellExecute = false, CreateNoWindow = true };
            start.ArgumentList.Add("--apply-update");
            start.ArgumentList.Add(parent.Id.ToString());
            start.ArgumentList.Add(processPath);
            Process.Start(start);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or System.ComponentModel.Win32Exception)
        {
            progress("Otomatik güncelleme kontrolü yapılamadı; yüklü sürümle devam ediliyor.", -1);
            return false;
        }
    }

    public static void ApplyAndRestart(string[] args)
    {
        if (args.Length < 3 || !int.TryParse(args[1], out var parentId)) throw new ArgumentException("Güncelleme başlatma bilgisi eksik.");
        var target = Path.GetFullPath(args[2]);
        var self = Environment.ProcessPath ?? throw new InvalidOperationException("Güncelleme dosyasının yolu bulunamadı.");
        if (!IsLauncherFile(target)) throw new InvalidOperationException("Hedef uygulama yolu geçersiz.");

        try { Process.GetProcessById(parentId).WaitForExit(30000); }
        catch (ArgumentException) { }

        var staging = target + ".nova-update";
        var backup = target + ".nova-backup";
        File.Copy(self, staging, overwrite: true);
        if (File.Exists(target)) File.Replace(staging, target, backup, ignoreMetadataErrors: true);
        else File.Move(staging, target);
        try { if (File.Exists(backup)) File.Delete(backup); } catch (IOException) { }
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    }

    private static bool IsLauncherFile(string path) =>
        Path.GetFileName(path).Equals("NovaLauncher.exe", StringComparison.OrdinalIgnoreCase) ||
        Path.GetFileName(path).Equals("NovaClient.exe", StringComparison.OrdinalIgnoreCase);

    private static bool TryParseVersion(string? tag, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag)) return false;
        var value = tag.Trim().TrimStart('v', 'V');
        var suffix = value.IndexOfAny(['-', '+']);
        if (suffix >= 0) value = value[..suffix];
        return Version.TryParse(value, out version!);
    }
}
