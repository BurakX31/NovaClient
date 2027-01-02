using System.Collections.Concurrent;
using System.IO;
using System.Text.RegularExpressions;

namespace NovaLauncher;

internal sealed class GameLaunchDiagnostics
{
    private readonly string _logPath;
    private readonly DateTime _started = DateTime.UtcNow;
    private readonly ConcurrentDictionary<string, byte> _missing = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _hints = new(StringComparer.Ordinal);

    // Only known Fabric dependency IDs are mapped to their Modrinth projects.
    internal static readonly IReadOnlyDictionary<string, string> Dependencies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["fabric-api"] = "fabric-api",
        ["yet_another_config_lib_v3"] = "yacl",
        ["fabric-language-kotlin"] = "fabric-language-kotlin",
        ["architectury"] = "architectury-api",
        ["collective"] = "collective",
        ["cloth-config"] = "cloth-config",
        ["placeholder-api"] = "placeholder-api"
    };

    internal GameLaunchDiagnostics(string gameDirectory) => _logPath = Path.Combine(gameDirectory, "logs", "latest.log");
    internal string[] Missing => _missing.Keys.ToArray();
    internal bool HasAuthWarning => _hints.ContainsKey("auth");
    internal bool HasMemoryError => _hints.ContainsKey("memory");
    internal bool HasVersionError => _hints.ContainsKey("version");
    internal bool HasNormalStop => _hints.ContainsKey("stopped");

    internal void Observe(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        if (line.Contains("[Render thread/INFO]: Stopping!", StringComparison.Ordinal)) _hints.TryAdd("stopped", 0);
        if (line.Contains("requires", StringComparison.OrdinalIgnoreCase) &&
            line.Contains("which is missing", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var id in Dependencies.Keys)
                if (Regex.IsMatch(line, @"(?<![\w-])" + Regex.Escape(id) + @"(?![\w-])", RegexOptions.IgnoreCase))
                    _missing.TryAdd(id, 0);
        }
        if (line.Contains("InvalidCredentialsException", StringComparison.OrdinalIgnoreCase) || line.Contains("Status: 401", StringComparison.OrdinalIgnoreCase)) _hints.TryAdd("auth", 0);
        if (line.Contains("OutOfMemoryError", StringComparison.OrdinalIgnoreCase)) _hints.TryAdd("memory", 0);
        if (line.Contains("incompatible mods", StringComparison.OrdinalIgnoreCase) || line.Contains("requires version", StringComparison.OrdinalIgnoreCase)) _hints.TryAdd("version", 0);
    }

    internal void ReadFreshLog()
    {
        try
        {
            if (!File.Exists(_logPath) || File.GetLastWriteTimeUtc(_logPath) < _started.AddSeconds(-2)) return;
            using var stream = new FileStream(_logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            while (reader.ReadLine() is { } line) Observe(line);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
