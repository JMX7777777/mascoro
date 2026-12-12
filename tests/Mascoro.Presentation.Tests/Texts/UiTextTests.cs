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

    /// <summary>Phase 16: dieselben Regeln für die englische Oberfläche.</summary>
    internal static readonly string[] ForbiddenEnglish = ["residual risk", "§", "BSIG", "redact", "token", "vault", "placeholder", "anonymi", "operator"];

    internal static readonly string[] AdminOnlyEnglish = ["KRITIS", "critical infrastructure"];

    internal static IEnumerable<string> ViolationsEnglish(string key, string text)
    {
        foreach (var word in ForbiddenEnglish.Concat(key.StartsWith("Admin_", StringComparison.Ordinal) ? [] : AdminOnlyEnglish))
        {
            if (text.Contains(word, StringComparison.OrdinalIgnoreCase))
                yield return $"{key}: „{word}“ in „{text}“";
        }
    }

    private static IReadOnlyList<(string Key, string Value)> Entries(string file = "UiText.resx")
    {
        var root = RepositoryRoot();
        var doc = XDocument.Load(Path.Combine(root, "src", "Mascoro.Presentation", "Resources", file));
        return doc.Root!.Elements("data").Select(d => ((string)d.Attribute("name")!, (string?)d.Element("value") ?? "")).ToList();
    }

    private static IReadOnlyList<(string Key, string Value)> English() => Entries("UiText.en.resx");

    /// <summary>Wörter, die in beiden Sprachen gleich sind.</summary>
    private static readonly HashSet<string> SameInBothLanguages = ["Mascoro", "OK", "Normal", "Person", "E-Mail", "IBAN", "Admin", "PDF", "Code", "Version {0}", "Warm"];

    [Fact]
    public void Every_text_has_an_english_version_and_nothing_more()
    {
        var german = Entries().Select(e => e.Key).ToHashSet();
        var english = English().Where(e => !string.IsNullOrWhiteSpace(e.Value)).Select(e => e.Key).ToHashSet();

        german.Except(english).Should().BeEmpty("jeder deutsche Text braucht eine englische Fassung");
        english.Except(german).Should().BeEmpty("keine englischen Texte ohne deutsches Gegenstück");
    }

    [Fact]
    public void English_texts_keep_the_same_insertion_marks()
    {
        var english = English().ToDictionary(e => e.Key, e => e.Value);
        var marks = new System.Text.RegularExpressions.Regex(@"\{\d+(?:[:,][^}]*)?\}");
        var problems = Entries().Where(e => english.ContainsKey(e.Key))
            .Where(e => !marks.Matches(e.Value).Select(m => m.Value).Order().SequenceEqual(marks.Matches(english[e.Key]).Select(m => m.Value).Order()))
            .Select(e => e.Key);

        problems.Should().BeEmpty("{0}, {1} … müssen in beiden Sprachen vorkommen");
    }

    [Fact]
    public void English_texts_are_really_english_and_avoid_technical_words()
    {
        var german = Entries().ToDictionary(e => e.Key, e => e.Value);
        var english = English();

        english.Where(e => e.Value.IndexOfAny(['ä', 'ö', 'ü', 'Ä', 'Ö', 'Ü', 'ß']) >= 0).Select(e => e.Key).Should().BeEmpty("keine Umlaute im Englischen");
        english.Where(e => german.TryGetValue(e.Key, out var de) && de == e.Value && !SameInBothLanguages.Contains(e.Value))
            .Select(e => e.Key).Should().BeEmpty("unübersetzt");
        english.SelectMany(e => ViolationsEnglish(e.Key, e.Value)).Should().BeEmpty();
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

    [Fact]
    public void Screen_texts_are_not_written_into_the_code()
    {
        // Phase 16: Jeder Text, den man liest, kommt aus UiText — sonst bliebe er beim Sprachwechsel deutsch.
        // Ausgenommen: Kern-Übersetzung (UserMessages/CoreMessages), Protokoll-Details („Grund=…“) und Programmierfehler.
        var literal = new System.Text.RegularExpressions.Regex(@"\$?@?""(?:[^""\\\n]|\\.)*""");
        var words = new System.Text.RegularExpressions.Regex(@"[A-Za-zÄÖÜäöüß]{2,}\s+[A-Za-zÄÖÜäöüß]{2,}");
        var dir = Path.Combine(RepositoryRoot(), "src", "Mascoro.Presentation");
        var found = new List<string>();
        foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(file);
            var path = file.Replace('\\', '/');
            if (path.Contains("/obj/", StringComparison.Ordinal) || path.Contains("/bin/", StringComparison.Ordinal)
                || name is "UserMessages.cs" or "CoreMessages.cs" or "CoreMessages.English.cs" or "AuditDetails.cs")
                continue;
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (line.TrimStart().StartsWith("//", StringComparison.Ordinal) || line.Contains("throw new InvalidOperationException", StringComparison.Ordinal)
                    || line.Contains("throw new FormatException", StringComparison.Ordinal))
                    continue;
                found.AddRange(literal.Matches(line).Select(m => m.Value).Where(v => words.IsMatch(v) && !v.Contains("Grund=", StringComparison.Ordinal))
                    .Select(v => $"{name}:{i + 1}: {v}"));
            }
        }

        found.Should().BeEmpty();
    }
}
