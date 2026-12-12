using Mascoro.Core.Exceptions;
using FluentAssertions;

namespace Mascoro.Presentation.Tests.Texts;

/// <summary>
/// Phase 15c — Meldungen aus dem Kern sind technisch (Log, Tests). Auf dem Bildschirm übersetzt <see cref="UserMessages.For"/>
/// die Fachwörter in Alltagssprache; der Inhalt der Meldung bleibt.
/// </summary>
public sealed class UserMessagesTests
{
    [Theory]
    [InlineData("Nur ein Operator darf Dokumente anonymisieren.", "Nur ein Bearbeiter darf Dokumente schützen.")]
    [InlineData("Nur ein Operator darf KI-Antworten zurückwandeln.", "Nur ein Bearbeiter darf KI-Antworten zurückholen.")]
    [InlineData("Ein neues Operator-Konto braucht einen angemeldeten Operator als Zeugen.", "Ein neues Bearbeiter-Konto braucht einen angemeldeten Bearbeiter als Zeugen.")]
    [InlineData("Die Vault-Datei ist beschädigt. Bitte eine Sicherung einspielen.", "Die Speicherdatei ist beschädigt. Bitte eine Sicherung einspielen.")]
    [InlineData("Vault konnte nicht geöffnet werden (falsches Passwort oder beschädigter Vault).", "Der Speicher konnte nicht geöffnet werden (falsches Passwort oder beschädigter Speicher).")]
    [InlineData("Unbekannter Platzhalter — Rückwandlung abgebrochen.", "Unbekannte Markierung — Zurückholen abgebrochen.")]
    [InlineData("Diese Rolle darf keine Platzhalter setzen oder zurückwandeln.", "Diese Rolle darf keine Markierungen setzen oder zurückholen.")]
    [InlineData("Tokenisierung fehlgeschlagen — Vorgang abgebrochen, keine Ausgabe.", "Schützen fehlgeschlagen — Vorgang abgebrochen, keine Ausgabe.")]
    [InlineData("Datei ist kein gültiger Mascoro-Vault.", "Datei ist kein gültiger Mascoro-Speicher.")]
    public void Core_messages_are_shown_in_everyday_words(string core, string expected) =>
        UserMessages.For(new VaultException(core)).Should().Be(expected);

    public static TheoryData<string> CoreMessages => new()
    {
        "Admin und Operator brauchen verschiedene Namen.",
        "Backup nicht möglich: Vault-Datei existiert nicht.",
        "Datei ist kein Mascoro-Vault mit Benutzerkonten.",
        "Den Notfallschlüssel kann ein Admin nur zusammen mit einem angemeldeten Operator erstellen.",
        "Der Platzhalter-Code ist bereits einem anderen Dokument zugeordnet.",
        "Beschädigter Platzhalter „[Person 1 · K7“ — Rückwandlung abgebrochen.",
        "Kein freier Platzhalter-Code gefunden — Vorgang abgebrochen, keine Ausgabe.",
        "Nur die Rolle Operator darf Platzhalter zurückverwandeln.",
        "Platzhalter eines Speichervorgangs gehören zu verschiedenen Dokumenten oder Codes.",
        "Platzhalter gehört zu einem anderen Dokument — Rückwandlung abgebrochen.",
        "Sicherung nicht möglich: Es gibt noch keinen Vault.",
        "Token existiert bereits im Vault; vorhandene Zuordnung wird nicht überschrieben.",
        "Ungültiges Platzhalter-Format — nichts gespeichert.",
        "Vault-Eintrag konnte nicht verifiziert werden (Manipulation erkannt).",
        "Vier-Augen-Prinzip: Es braucht einen Admin und einen Operator aus der Sicherung.",
        "Wiederherstellung fehlgeschlagen; der bestehende Vault ist unverändert.",
    };

    [Theory]
    [MemberData(nameof(CoreMessages))]
    public void No_core_message_shows_a_technical_word(string core)
    {
        var shown = UserMessages.For(new VaultException(core));

        UiTextTests.Violations("Error", shown).Should().BeEmpty();
    }
}
