using Mascoro.Core.Exceptions;
using FluentAssertions;

namespace Mascoro.Core.Tests.Domain;

/// <summary>
/// RED: Eigene Fehlerart für Datei-Lesen/-Bereinigen (Phase 4), damit die Pipeline
/// Dateiprobleme gezielt abfangen kann (Fail-Closed) — Teil der Mascoro-Fehlerhierarchie.
/// </summary>
public class DocumentProcessingExceptionTests
{
    [Fact]
    public void Is_an_MASCORO_exception_and_keeps_its_message()
    {
        var ex = new DocumentProcessingException("DOCX konnte nicht gelesen werden.");

        ex.Should().BeAssignableTo<MascoroException>();
        ex.Message.Should().Be("DOCX konnte nicht gelesen werden.");
        ex.InnerException.Should().BeNull("innere Fehler können Pfade oder Inhalte enthalten");
    }
}
