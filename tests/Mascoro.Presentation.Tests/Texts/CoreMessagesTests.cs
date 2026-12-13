using System.Text.RegularExpressions;
using FluentAssertions;
using Mascoro.Application.Settings;
using Mascoro.Core.Exceptions;

namespace Mascoro.Presentation.Tests.Texts;

/// <summary>
/// Phase 16 — Meldungen aus dem Programmkern bleiben im Kern deutsch (Protokolle, Tests) und werden für die englische Oberfläche
/// übersetzt. Der Abdeckungstest liest den Quelltext: Jede neue Meldung braucht ihre englische Fassung, sonst schlägt er fehl.
/// </summary>
[Collection(nameof(LanguageCollection))]
public sealed partial class CoreMessagesTests : IDisposable
{
    public void Dispose() => Localization.Apply(AppLanguages.German);

    private static readonly string[] Forbidden = ["residual risk", "§", "BSIG", "redact", "token", "vault", "placeholder", "anonymi", "operator"];

    /// <summary>Ausnahmen, deren Meldung nie auf dem Bildschirm erscheint (Programmierfehler) — <c>UserMessages.For</c> zeigt sie nicht.</summary>
    private static readonly HashSet<string> NeverShown =
    [
        "InvalidOperationException", "NotSupportedException", "ObjectDisposedException", "ArgumentOutOfRangeException",
        "ArgumentNullException", "OperationCanceledException", "FormatException", "InvalidDataException",
    ];

    [GeneratedRegex("""new\s+(\w+Exception)\s*\(\s*((?:\$?@?"(?:[^"\\\n]|\\.)*"\s*\+?\s*)+)""")]
    private static partial Regex Throw();

    /// <summary>Konstanten, deren Beschreibung mit „Meldung“ beginnt, sind sichtbare Meldungen (Phase 18: Leser-Meldungen).</summary>
    [GeneratedRegex("""///\s*<summary>Meldung[^\n]*\n\s*(?:public|internal|private)\s+const\s+string\s+\w+\s*=\s*("(?:[^"\\\n]|\\.)*")""")]
    private static partial Regex MessageConstant();

    [GeneratedRegex("""(\$?)@?"((?:[^"\\\n]|\\.)*)" """)]
    private static partial Regex Part();

    [GeneratedRegex(@"\{[^{}]*(?:\{[^{}]*\}[^{}]*)*\}")]
    private static partial Regex Interpolation();

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex Mark();

    private static string Template(string literals)
    {
        var n = 0;
        return string.Concat(Part().Matches(literals + " ").Select(m =>
        {
            var text = m.Groups[2].Value.Replace("\\\"", "\"", StringComparison.Ordinal);
            return m.Groups[1].Value == "$" ? Interpolation().Replace(text, _ => "{" + n++ + "}") : text;
        }));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Mascoro.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Mascoro.sln nicht gefunden.");
    }

    /// <summary>Alle Meldungen sichtbarer Ausnahmen im Quelltext (ohne Oberfläche, deren Texte in UiText stehen).</summary>
    private static HashSet<string> MessagesInSource()
    {
        var src = Path.Combine(RepoRoot(), "src");
        var messages = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            var path = file.Replace('\\', '/');
            if (path.Contains("/obj/", StringComparison.Ordinal) || path.Contains("/bin/", StringComparison.Ordinal) || path.Contains("/Mascoro.UI/", StringComparison.Ordinal))
                continue;
            var source = File.ReadAllText(file);
            foreach (Match m in Throw().Matches(source))
                if (!NeverShown.Contains(m.Groups[1].Value))
                    messages.Add(Template(m.Groups[2].Value));
            foreach (Match m in MessageConstant().Matches(source))
                messages.Add(Template(m.Groups[1].Value));
        }
        return messages;
    }

    [Fact]
    public void Every_message_of_the_program_core_has_an_english_version()
    {
        var inSource = MessagesInSource();
        inSource.Should().HaveCountGreaterThan(150, "der Quelltext-Leser muss die Meldungen wirklich finden");

        inSource.Except(CoreMessages.EnglishTemplates.Keys).Should().BeEmpty("jede Meldung braucht eine englische Fassung");
        CoreMessages.EnglishTemplates.Keys.Except(inSource).Should().BeEmpty("veraltete Übersetzungen entfernen");
    }

    [Fact]
    public void English_core_messages_keep_their_marks_and_avoid_technical_words()
    {
        foreach (var (german, english) in CoreMessages.EnglishTemplates)
        {
            Mark().Matches(english).Select(m => m.Value).Order().Should().Equal(Mark().Matches(german).Select(m => m.Value).Order(), english);
            english.Should().NotMatchRegex("[äöüÄÖÜß]", "englisch, nicht deutsch");
            foreach (var word in Forbidden)
                english.Contains(word, StringComparison.OrdinalIgnoreCase).Should().BeFalse($"„{english}“ enthält das Fachwort „{word}“");
        }
        foreach (var english in CoreMessages.EnglishFragments.Values)
            foreach (var word in Forbidden)
                english.Contains(word, StringComparison.OrdinalIgnoreCase).Should().BeFalse($"„{english}“ enthält das Fachwort „{word}“");
    }

    [Fact]
    public void German_screen_keeps_the_everyday_german_message()
    {
        Localization.Apply(AppLanguages.German);
        UserMessages.For(new VaultException("Vault-Datei existiert nicht.")).Should().Be("Speicherdatei existiert nicht.");
    }

    [Fact]
    public void English_screen_shows_the_english_message()
    {
        Localization.Apply(AppLanguages.English);
        UserMessages.For(new VaultException("Benutzername oder Passwort falsch.")).Should().Be("Wrong user name or password.");
        UserMessages.For(new ArgumentException("Das Passwort muss mindestens 12 Zeichen haben.", "password"))
            .Should().Be("The password needs at least 12 characters.");
    }

    [Fact]
    public void German_parts_inside_a_message_are_translated_too()
    {
        Localization.Apply(AppLanguages.English);
        UserMessages.For(new UnauthorizedAccessException("Diese Rolle darf nicht: Audit-Log lesen."))
            .Should().Be("This role may not: read the activity log.");
        UserMessages.For(new VaultException("Zu viele Fehlversuche. Nächster Versuch in 30 Sekunden möglich."))
            .Should().Be("Too many failed attempts. Next attempt possible in 30 seconds.");
        UserMessages.For(new VaultException("Zu viele Fehlversuche. Nächster Versuch in 1 Minute möglich."))
            .Should().Be("Too many failed attempts. Next attempt possible in 1 minute.");
        UserMessages.For(new ArgumentException("Teil 2 ist falsch abgetippt (Prüfsumme stimmt nicht). Bitte Zeichen für Zeichen vergleichen."))
            .Should().StartWith("Part 2 ");
    }

    [Fact]
    public void A_message_inside_a_message_is_translated_as_well()
    {
        Localization.Apply(AppLanguages.English);
        UserMessages.For(new VaultException("Operator-Anmeldung an der Sicherung fehlgeschlagen: Benutzername oder Passwort falsch."))
            .Should().Be("Editor sign-in to the backup failed: Wrong user name or password.");
    }

    [Fact]
    public void An_unknown_message_is_not_hidden()
    {
        // Fehlt eine Übersetzung trotz Abdeckungstest (z. B. zusammengesetzte Meldung), bleibt der Grund lesbar statt verschwiegen.
        Localization.Apply(AppLanguages.English);
        UserMessages.For(new VaultException("Etwas ganz Neues.")).Should().Be("Etwas ganz Neues.");
    }
}
