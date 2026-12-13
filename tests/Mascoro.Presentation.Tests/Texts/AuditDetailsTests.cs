using FluentAssertions;

namespace Mascoro.Presentation.Tests.Texts;

/// <summary>
/// Phase 16 — Protokoll-Details werden deutsch gespeichert („Rolle=Admin; Grund=abgemeldet“): der KRITIS-Bericht liest sie so,
/// und das Protokoll ist ein Nachweis, der sich nie ändert. Auf der englischen Oberfläche werden sie nur für die Anzeige übersetzt.
/// </summary>
public sealed class AuditDetailsTests
{
    [Theory]
    [InlineData("Rolle=Admin", "Role=Admin")]
    [InlineData("Vergröbert=3", "Generalised=3")]
    [InlineData("Rolle=Operator", "Role=Editor")]
    [InlineData("Grund=abgemeldet", "Reason=signed out")]
    [InlineData("Grund=15 Minuten ohne Eingabe", "Reason=15 minutes without input")]
    [InlineData("Aktion=Audit-Log lesen; Rolle=Viewer", "Action=read the activity log; Role=Read only")]
    [InlineData("Teile=2; Rolle=Operator (Vier-Augen)", "Parts=2; Role=Editor (four eyes)")]
    [InlineData("Vault eingerichtet; Konten=2", "Set up; Accounts=2")]
    [InlineData("Paket=kanzlei; an", "Package=kanzlei; on")]
    [InlineData("Paket=mein-paket; eingespielt; Version=1.2", "Package=mein-paket; added; Version=1.2")]
    [InlineData("Eigene Begriffe: +1 Muster", "Own terms: +1 pattern")]
    [InlineData("Eigene Begriffe: -1", "Own terms: -1")]
    [InlineData("Einträge=3; Frist=90 Tage", "Entries=3; Period=90 days")]
    [InlineData("Verlauf-Frist=30 Tage (vorher 90)", "History period=30 days (before 90)")]
    [InlineData("Anzahl=2; Grund=365 Tage ohne Treffer", "Count=2; Reason=365 days without a match")]
    [InlineData("Einträge=12; Zeitraum=2026-11-01 bis 2026-11-30", "Entries=12; Period=2026-11-01 to 2026-11-30")]
    [InlineData("Modus=CriticalInfrastructure; Format=.docx; Platzhalter=3; Nachgeschwärzt=1", "Level=Highest; Format=.docx; Markers=3; Protected in addition=1")]
    public void Details_are_shown_in_english(string german, string english) =>
        AuditDetails.ToEnglish(german).Should().Be(english);

    [Fact]
    public void Unknown_parts_stay_as_they_are()
    {
        AuditDetails.ToEnglish("Neu=etwas; ganz frei").Should().Be("Neu=etwas; ganz frei");
        AuditDetails.ToEnglish("").Should().BeEmpty();
    }
}
