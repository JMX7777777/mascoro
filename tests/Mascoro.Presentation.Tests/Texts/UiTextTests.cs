using System.Xml.Linq;
using FluentAssertions;
using Mascoro.Application.Common;

namespace Mascoro.Presentation.Tests.Texts;

/// <summary>Phase 15c — alle Bildschirmtexte stehen in UiText.resx und kommen ohne Fachwörter aus (Spec §5.2 „Sprache“).</summary>
public sealed class UiTextTests
{
    /// <summary>Verboten auf allen Bildschirmen (Teilwörter, ohne Groß-/Kleinschreibung).</summary>
    internal static readonly string[] Forbidden = ["Restrisiko", "§", "BSIG", "schwärz", "Token", "Vault", "Platzhalter", "anonymisier", "Operator"];

    /// <summary>Nur in Admin-Bildschirmen erlaubt (Schlüssel beginnt mit <c>Admin_</c>).</summary>
    internal static readonly string[] AdminOnly = ["KRITIS", "Tresor"];

    internal static IEnumerable<string> Violations(string key, string text)
    {
        foreach (var word in Forbidden.Concat(key.StartsWith("Admin_", StringComparison.Ordinal) ? [] : AdminOnly))
        {
            if (text.Contains(word, StringComparison.OrdinalIgnoreCase))
                yield return $"{key}: „{word}“ in „{text}“";
        }
    }

    private static IReadOnlyList<(string Key, string Value)> Entries()
    {
        var root = RepositoryRoot();
        var doc = XDocument.Load(Path.Combine(root, "src", "Mascoro.Presentation", "Resources", "UiText.resx"));
        return doc.Root!.Elements("data").Select(d => ((string)d.Attribute("name")!, (string?)d.Element("value") ?? "")).ToList();
    }

    [Fact]
    public void Screen_texts_avoid_technical_words() =>
        Entries().SelectMany(e => Violations(e.Key, e.Value)).Should().BeEmpty();

    [Fact]
    public void Every_text_is_present_and_not_empty()
    {
        var entries = Entries();
        entries.Should().NotBeEmpty();
        entries.Where(e => string.IsNullOrWhiteSpace(e.Value)).Select(e => e.Key).Should().BeEmpty();
        entries.Select(e => e.Key).Should().OnlyHaveUniqueItems();
        UiText.Mode_Normal.Should().Be(Entries().Single(e => e.Key == "Mode_Normal").Value, "die stark typisierte Klasse liest dieselbe Datei");
    }

    [Fact]
    public void Modes_have_everyday_names()
    {
        UserMessages.ModeTitle(ProcessingMode.Standard).Should().Be("Normal");
        UserMessages.ModeTitle(ProcessingMode.Extended).Should().Be("Streng");
        UserMessages.ModeTitle(ProcessingMode.CriticalInfrastructure).Should().Be("Höchste Sicherheit");
    }

    [Fact]
    public void Event_titles_avoid_technical_words()
    {
        // Auch Bearbeiter sehen Ereignisse (Mein Protokoll) — darum auch ohne KRITIS/Tresor.
        var titles = Enum.GetValues<AuditEventType>().Select(t => (t.ToString(), UserMessages.EventTitle(t))).ToList();
        titles.SelectMany(t => Violations(t.Item1, t.Item2)).Should().BeEmpty();
        titles.Should().NotContain(t => t.Item2 == t.Item1, "jedes Ereignis hat einen deutschen Titel");
    }

    internal static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Mascoro.sln")))
                return dir.FullName;
        }
        throw new InvalidOperationException("Mascoro.sln nicht gefunden.");
    }
}
