using System.Text.Json;
using System.Text.Json.Serialization;
using Mascoro.Application.Settings;

namespace Mascoro.Infrastructure.Settings;

/// <summary>Phase 15c: <c>&lt;LocalApplicationData&gt;/Mascoro/settings.json</c> — Stil und Sprache, nichts Vertrauliches.</summary>
public sealed class JsonAppSettingsStore(string? path = null) : IAppSettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "Mascoro", "settings.json");

    private readonly string _path = path ?? DefaultPath;

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
                return new AppSettings();
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), Options);
            return settings is not null && Enum.IsDefined(settings.Style) && Enum.IsDefined(settings.Language) ? settings : new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(settings, Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // Die Wahl gilt dann nur bis zum Beenden — kein Grund, die App zu stören.
        }
    }
}
