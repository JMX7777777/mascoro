using FluentAssertions;
using Mascoro.Core.Domain;
using Mascoro.Infrastructure.Detection;
using Mascoro.Infrastructure.Detection.Dsgvo;

namespace Mascoro.Infrastructure.Tests.Detection;

/// <summary>Phase 17 — Grenzen der englischen Regeln: nur mit Stichwort oder gültiger Form, und keine neuen Fehlalarme in deutschen Texten.</summary>
public sealed class EnglishRecognizerTests
{
    private static async Task<IReadOnlyList<Entity>> Find(string text) =>
        (await new DsgvoEngine().DetectEntitiesAsync(new Document(Guid.CreateVersion7(), "/test/en.txt", text, []))).Entities;

    [Theory]
    [InlineData("AB123456C", true)]
    [InlineData("QQ123456C", false)] // QQ ist für Beispiele reserviert
    [InlineData("DA123456C", false)] // D als erster Buchstabe nie vergeben
    [InlineData("GB123456C", false)]
    [InlineData("AO123456C", false)] // O als zweiter Buchstabe nie vergeben
    public void National_insurance_prefixes_follow_the_official_rules(string value, bool valid) =>
        EnglishRecognizers.IsValidNiPrefix(value).Should().Be(valid);

    [Fact]
    public async Task Reserved_national_insurance_numbers_count_only_behind_the_keyword()
    {
        (await Find("Reference QQ 12 34 56 C attached.")).Should().NotContain(e => e.Type == EntityType.SocialSecurity);
        (await Find("NI number: QQ 12 34 56 C")).Should().Contain(e => e.Type == EntityType.SocialSecurity && e.OriginalValue == "QQ 12 34 56 C");
    }

    [Fact]
    public async Task Social_security_numbers_count_only_behind_the_keyword()
    {
        (await Find("Part 078-05-1120 was replaced.")).Should().NotContain(e => e.Type == EntityType.SocialSecurity);
        (await Find("SSN: 078-05-1120")).Should().Contain(e => e.Type == EntityType.SocialSecurity);
    }

    [Fact]
    public async Task British_numbers_without_country_code_count_only_behind_a_phone_keyword()
    {
        (await Find("Telephone 0113 496 0821")).Should().Contain(e => e.Type == EntityType.Phone && e.OriginalValue == "0113 496 0821");
        (await Find("Batch 0113 496 0821 was delivered.")).Should().NotContain(e => e.Type == EntityType.Phone);
    }

    [Theory]
    [InlineData("The resident, aged 67, was not at home.", "67")]
    [InlineData("Mr Hughes (81 years old) was not at home.", "81")]
    [InlineData("a 52-year-old woman reported the smell of gas", "52")]
    public async Task Ages_are_found(string text, string age) =>
        (await Find(text)).Should().Contain(e => e.Type == EntityType.DateOfBirth && e.OriginalValue == age);

    [Theory]
    [InlineData("Yours sincerely,\nMargaret Holloway", "Margaret Holloway")]
    [InlineData("Best regards,\nMichael Brennan\nCustomer Service", "Michael Brennan")]
    [InlineData("Regards,\nTom Ellery", "Tom Ellery")]
    public async Task Names_after_english_closings_are_found_by_the_rules(string text, string name) =>
        (await Find(text)).Should().Contain(e => e.Type == EntityType.Person && e.OriginalValue == name);

    [Fact]
    public async Task English_salutations_inside_lists_are_not_part_of_the_name()
    {
        var found = await Find("Present: Ms Olivia Bennett, Mrs Pauline Ward and Mr Colin Ridley");

        found.Where(e => e.Type == EntityType.Person).Select(e => e.OriginalValue)
            .Should().Equal("Olivia Bennett", "Pauline Ward", "Colin Ridley");
    }

    [Theory]
    [InlineData("Station Road is closed until further notice.")]
    [InlineData("Main Street businesses reported fewer complaints.")]
    [InlineData("We replaced 300 meters of pipe in 2024.")]
    [InlineData("The password policy requires at least 12 characters.")]
    [InlineData("The User Interface was redesigned.")]
    public async Task Ordinary_english_sentences_have_no_findings(string text) =>
        (await Find(text)).Should().BeEmpty();

    [Theory]
    [InlineData("Ms-Word-Dateien werden unterstützt.")]
    [InlineData("Die Anlage wurde 2019 erneuert, Dr. Wenzel war nicht beteiligt.", "Wenzel")]
    [InlineData("Kosten: 12 Euro pro Monat, gültig ab 1. Mai 2026.")]
    [InlineData("Im Bereich Customer Service arbeiten 12 Personen.")]
    public async Task German_texts_get_no_new_false_alarms(string text, string? onlyPerson = null)
    {
        var found = await Find(text);

        if (onlyPerson is null)
            found.Should().BeEmpty(text);
        else
            found.Should().ContainSingle().Which.OriginalValue.Should().Be(onlyPerson);
    }
}
