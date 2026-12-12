using Mascoro.Infrastructure.Logging;
using FluentAssertions;

namespace Mascoro.Core.Tests.Infrastructure;

/// <summary>
/// RED: Tests für LogSanitizer und SecureLogger.
/// LogSanitizer muss ALLE gängigen Datenleckpfade in Log-Strings schließen.
/// </summary>
public class LogSanitizerTests
{
    [Fact]
    public void Sanitize_replaces_email_address_with_placeholder()
    {
        var result = LogSanitizer.Sanitize("Benutzer test@example.com hat sich angemeldet");

        result.Should().Be("Benutzer [EMAIL_REDACTED] hat sich angemeldet");
        result.Should().NotContain("test@example.com");
    }

    [Fact]
    public void Sanitize_replaces_multiple_emails()
    {
        var result = LogSanitizer.Sanitize("Von: a@b.com An: c@d.de");

        result.Should().NotContain("a@b.com");
        result.Should().NotContain("c@d.de");
        result.Should().Contain("[EMAIL_REDACTED]");
    }

    [Fact]
    public void Sanitize_replaces_IBAN_with_placeholder()
    {
        var result = LogSanitizer.Sanitize("Zahlung via DE89370400440532013000");

        result.Should().Be("Zahlung via [IBAN_REDACTED]");
        result.Should().NotContain("DE89370400440532013000");
    }

    [Fact]
    public void Sanitize_replaces_German_phone_number_with_placeholder()
    {
        var result = LogSanitizer.Sanitize("Ruf an: +49 30 1234567");

        result.Should().NotContain("+49 30 1234567");
        result.Should().Contain("[PHONE_REDACTED]");
    }

    [Fact]
    public void Sanitize_replaces_phone_without_country_code()
    {
        var result = LogSanitizer.Sanitize("Tel: 030/1234-5678 angerufen");

        result.Should().NotContain("030/1234-5678");
        result.Should().Contain("[PHONE_REDACTED]");
    }

    [Fact]
    public void Sanitize_string_without_PII_stays_unchanged()
    {
        var clean = "Verarbeitung von Datei 'report.docx' gestartet, Modus: Standard";
        var result = LogSanitizer.Sanitize(clean);

        result.Should().Be(clean);
    }

    [Fact]
    public void Sanitize_null_returns_empty_string()
    {
        var result = LogSanitizer.Sanitize(null!);

        result.Should().BeEmpty();
    }

    [Fact]
    public void Sanitize_replaces_all_PII_types_in_one_string()
    {
        var mixed = "User max@evil.com, Tel +49 171 1234567, IBAN DE89370400440532013000";
        var result = LogSanitizer.Sanitize(mixed);

        result.Should().NotContain("max@evil.com");
        result.Should().NotContain("+49 171 1234567");
        result.Should().NotContain("DE89370400440532013000");
        result.Should().Contain("[EMAIL_REDACTED]");
        result.Should().Contain("[IBAN_REDACTED]");
        result.Should().Contain("[PHONE_REDACTED]");
    }

    [Fact]
    public void Sanitize_replaces_MASCORO_token_value_with_placeholder()
    {
        // Token-Werte selbst dürfen nicht in Logs erscheinen (könnten re-identifiziert werden)
        var withToken = "Token verarbeitet: [Geschützte Stelle 12 · K7Q2] und [Person 1 · K7Q2]";
        var result = LogSanitizer.Sanitize(withToken);

        result.Should().Be("Token verarbeitet: [TOKEN_REDACTED] und [TOKEN_REDACTED]");
        result.Should().Contain("[TOKEN_REDACTED]");
    }
}
