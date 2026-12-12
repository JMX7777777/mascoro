using FluentAssertions;
using Mascoro.Application.Settings;
using Mascoro.Infrastructure.Settings;

namespace Mascoro.Infrastructure.Tests.Settings;

/// <summary>Phase 15c — die Stil-Wahl liegt pro Betriebssystem-Konto in settings.json; kaputte Dateien schaden nie.</summary>
public sealed class JsonAppSettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mascoro-settings-tests", Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            foreach (var f in Directory.GetFiles(_dir))
                File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Missing_file_gives_automatic() =>
        new JsonAppSettingsStore(FilePath).Load().Should().Be(new AppSettings(AppStyle.Automatic));

    [Fact]
    public void Saved_style_is_loaded_again()
    {
        new JsonAppSettingsStore(FilePath).Save(new AppSettings(AppStyle.Warm));

        new JsonAppSettingsStore(FilePath).Load().Style.Should().Be(AppStyle.Warm);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("{\"Style\":\"Neon\"}")]
    [InlineData("{\"Style\":42}")]
    [InlineData("null")]
    [InlineData("[1,2]")]
    public void Broken_or_empty_file_gives_automatic(string content)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, content);

        new JsonAppSettingsStore(FilePath).Load().Style.Should().Be(AppStyle.Automatic);
    }

    [Fact]
    public void Saving_into_a_read_only_place_does_not_throw()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{}");
        File.SetAttributes(FilePath, FileAttributes.ReadOnly);
        var store = new JsonAppSettingsStore(FilePath);

        FluentActions.Invoking(() => store.Save(new AppSettings(AppStyle.Dark))).Should().NotThrow();
        // Ein Pfad unter einer Datei kann nie angelegt werden.
        FluentActions.Invoking(() => new JsonAppSettingsStore(Path.Combine(FilePath, "x", "settings.json")).Save(new AppSettings(AppStyle.Dark)))
            .Should().NotThrow();
    }

    [Fact]
    public void Saved_language_is_loaded_again()
    {
        new JsonAppSettingsStore(FilePath).Save(new AppSettings(AppStyle.Dark, AppLanguage.English));

        new JsonAppSettingsStore(FilePath).Load().Should().Be(new AppSettings(AppStyle.Dark, AppLanguage.English));
    }

    [Fact]
    public void File_from_an_older_version_keeps_its_style_and_chooses_the_language_automatically()
    {
        // Phase 16: Dateien aus 1.0.x kennen noch keine Sprache.
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "{\"Style\":\"Warm\"}");

        new JsonAppSettingsStore(FilePath).Load().Should().Be(new AppSettings(AppStyle.Warm, AppLanguage.Automatic));
    }

    [Theory]
    [InlineData("{\"Style\":\"Warm\",\"Language\":\"Klingonisch\"}")]
    [InlineData("{\"Style\":\"Warm\",\"Language\":7}")]
    public void Unknown_language_gives_the_defaults(string content)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, content);

        new JsonAppSettingsStore(FilePath).Load().Should().Be(new AppSettings());
    }

    [Fact]
    public void File_lives_in_the_mascoro_app_data_folder() =>
        JsonAppSettingsStore.DefaultPath.Replace('\\', '/').Should().EndWith("Mascoro/settings.json");
}
