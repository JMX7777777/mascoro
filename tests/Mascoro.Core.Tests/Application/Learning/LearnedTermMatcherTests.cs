using System.Diagnostics;
using FluentAssertions;
using Mascoro.Application.Learning;
using Mascoro.Application.Repositories;
using Mascoro.Core.Domain;
using Xunit;

namespace Mascoro.Core.Tests.Application.Learning;

/// <summary>Phase 15d: gelernte Werte finden — ganzes Wort, Groß/klein egal, deutsche Endungen, nie bestehende Fundstellen zerschneiden.</summary>
public sealed class LearnedTermMatcherTests
{
    private static LearnedTerm Term(string value, EntityType type = EntityType.Unknown) =>
        new(Guid.CreateVersion7(), value, type, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

    private static Document Doc(string text, params Entity[] entities) => new(Guid.CreateVersion7(), "x.txt", text, entities);

    private static IEnumerable<string> Found(string text, params string[] terms) =>
        LearnedTermMatcher.Apply(Doc(text), terms.Select(t => Term(t)).ToList()).Document.Entities
            .Select(e => text[e.StartIndex..e.EndIndex]);

    [Fact]
    public void Finds_whole_word_case_insensitive()
    {
        Found("Herr huber kam. HUBER ging. Huberstraße, Schuhuber.", "Huber").Should().Equal("huber", "HUBER");
    }

    [Fact]
    public void Finds_german_endings()
    {
        Found("Hubers Hof, Huber' Hund, Huber’ Katze, Hubermanns Laden, Huberes Feld", "Huber")
            .Should().Equal("Hubers", "Huber'", "Huber’", "Huberes");
    }

    [Fact]
    public void Entity_carries_learned_type_and_original_spelling()
    {
        var result = LearnedTermMatcher.Apply(Doc("Gruß an huber"), [Term("Huber", EntityType.Person)]);

        result.Document.Entities.Should().ContainSingle()
            .Which.Should().Be(new Entity(EntityType.Person, 8, 13, "huber"));
    }

    [Fact]
    public void Never_cuts_existing_entities()
    {
        const string text = "Anna Huber ruft an. Huber kommt.";
        var existing = new Entity(EntityType.Person, 0, 10, "Anna Huber");

        var result = LearnedTermMatcher.Apply(Doc(text, existing), [Term("Huber")]);

        result.Document.Entities.Should().HaveCount(2);
        result.Document.Entities[0].Should().Be(existing);
        result.Document.Entities[1].StartIndex.Should().Be(20);
    }

    [Fact]
    public void Multi_word_terms_match_and_longer_wins()
    {
        Found("Treffen im Gasthof Linde, dann Linde.", "Linde", "Gasthof Linde").Should().Equal("Gasthof Linde", "Linde");
    }

    [Fact]
    public void Longer_term_with_same_first_word_wins()
    {
        Found("Im Gasthof Linde, dann im Gasthof.", "Gasthof", "Gasthof Linde").Should().Equal("Gasthof Linde", "Gasthof");
    }

    [Fact]
    public void Multi_word_term_does_not_match_inside_a_longer_word()
    {
        // „Gasthof Linde“ steckt am Anfang von „Gasthof Lindenhof“ und „Gasthof Lindesheim“ — das sind andere Namen.
        Found("Gasthof Lindenhof und Gasthof Lindesheim", "Gasthof Linde").Should().BeEmpty();
    }

    [Fact]
    public void Short_terms_are_ignored()
    {
        Found("Xa und xa", "Xa").Should().BeEmpty();
    }

    [Fact]
    public void Returns_ids_of_terms_that_hit()
    {
        var huber = Term("Huber");
        var linde = Term("Linde");

        LearnedTermMatcher.Apply(Doc("nur huber"), [huber, linde]).Hits.Should().Equal(huber.Id);
    }

    [Fact]
    public void No_terms_leave_document_unchanged()
    {
        var doc = Doc("Huber");

        LearnedTermMatcher.Apply(doc, []).Document.Should().BeSameAs(doc);
    }

    [Fact]
    public void Long_text_with_many_terms_is_fast()
    {
        // So viele Begriffe, wie der Speicher höchstens annimmt (ILearnedTermsRepository.MaximumCount).
        var terms = Enumerable.Range(0, ILearnedTermsRepository.MaximumCount).Select(i => Term($"Begriff{i:D5}x")).ToList();
        var text = string.Concat(Enumerable.Repeat("Das ist ein Satz ohne Treffer, aber mit Begriff04242x darin. ", 17_000));
        var watch = Stopwatch.StartNew();

        var result = LearnedTermMatcher.Apply(Doc(text), terms);

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
        result.Document.Entities.Should().HaveCount(17_000);
    }
}
