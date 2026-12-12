using Mascoro.Infrastructure.Detection;
using FluentAssertions;

namespace Mascoro.Infrastructure.Tests.Detection;

/// <summary>Prüfziffern verhindern, dass beliebige Zahlenfolgen als IBAN/Steuer-ID/… gelten.</summary>
public sealed class ChecksumTests
{
    [Theory]
    [InlineData("DE89370400440532013000")]
    [InlineData("DE89 3704 0044 0532 0130 00")]
    [InlineData("AT36 2188 9582 0130 4782")]
    [InlineData("NL87 ABNA 9548 7386 49")]
    [InlineData("de89370400440532013000")]
    public void Valid_IBANs_are_accepted(string iban) => Checksums.IsValidIban(iban).Should().BeTrue();

    [Theory]
    [InlineData("DE89370400440532013001")]   // eine Ziffer falsch
    [InlineData("DE8937040044053201300")]    // zu kurz für DE
    [InlineData("XX89370400440532013000")]   // unbekanntes Land
    [InlineData("DE89 3704 0044 0532 0130 0X")]
    [InlineData("")]
    public void Invalid_IBANs_are_rejected(string iban) => Checksums.IsValidIban(iban).Should().BeFalse();

    [Theory]
    [InlineData("86095742719")]
    [InlineData("65388297184")]
    [InlineData("77 620 983 519")]
    public void Valid_tax_ids_are_accepted(string id) => Checksums.IsValidGermanTaxId(id).Should().BeTrue();

    [Theory]
    [InlineData("65388297185")]   // Prüfziffer falsch
    [InlineData("06095742719")]   // beginnt mit 0
    [InlineData("12345678903")]   // keine Ziffer doppelt → unzulässige Verteilung
    [InlineData("1234567890")]    // zu kurz
    public void Invalid_tax_ids_are_rejected(string id) => Checksums.IsValidGermanTaxId(id).Should().BeFalse();

    [Theory]
    [InlineData("65 170839 J 003")]
    [InlineData("42 090962 O 179")]
    [InlineData("65080754G853")]
    public void Valid_pension_insurance_numbers_are_accepted(string number) =>
        Checksums.IsValidPensionInsuranceNumber(number).Should().BeTrue();

    [Theory]
    [InlineData("65 170839 J 004")]  // Prüfziffer falsch
    [InlineData("65 173439 J 003")]  // kein gültiger Monat (34)
    [InlineData("65 170839 3 003")]  // Buchstabe fehlt
    public void Invalid_pension_insurance_numbers_are_rejected(string number) =>
        Checksums.IsValidPensionInsuranceNumber(number).Should().BeFalse();

    [Theory]
    [InlineData("53420142283", true)]
    [InlineData("53420142284", false)]
    [InlineData("5342014228", false)]
    public void Market_location_ids_are_checked(string id, bool valid) =>
        Checksums.IsValidMarketLocationId(id).Should().Be(valid);

    [Theory]
    [InlineData("9870419390716", true)]
    [InlineData("4043596545414", true)]
    [InlineData("9870419390717", false)]
    [InlineData("987041939071", false)]
    public void Gln_ean13_codes_are_checked(string code, bool valid) =>
        Checksums.IsValidGln(code).Should().Be(valid);
}
