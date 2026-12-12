using Mascoro.Application.Repositories;
using Mascoro.Core.Domain;

namespace Mascoro.Core.Tests.Application.Learning;

/// <summary>Gelernte Werte im Speicher — Verhalten wie der echte Speicher (Länge, Doppelte, Rollen über <see cref="Allowed"/>).</summary>
internal sealed class FakeLearnedTerms(TimeProvider? clock = null) : ILearnedTermsRepository
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public List<LearnedTerm> Terms { get; } = [];

    /// <summary><c>false</c> = Rolle ohne Schlüssel (Admin/Viewer).</summary>
    public bool Allowed { get; set; } = true;

    /// <summary>Lässt den nächsten Schreibzugriff scheitern.</summary>
    public bool FailOnWrite { get; set; }

    public Task<IReadOnlyList<LearnedTerm>> ListAsync(CancellationToken cancellationToken = default)
    {
        Require();
        return Task.FromResult<IReadOnlyList<LearnedTerm>>(Terms.OrderByDescending(t => t.Learned).ToList());
    }

    public Task<int> AddAsync(IReadOnlyCollection<string> values, EntityType type, CancellationToken cancellationToken = default)
    {
        Require();
        if (FailOnWrite)
            throw new IOException("Schreiben gescheitert (Test).");
        var now = _clock.GetUtcNow();
        var added = 0;
        foreach (var value in values.Select(v => v.Trim()))
        {
            if (value.Length < ILearnedTermsRepository.MinimumLength || Terms.Any(t => string.Equals(t.Value, value, StringComparison.OrdinalIgnoreCase)))
                continue;
            Terms.Add(new LearnedTerm(Guid.CreateVersion7(), value, type, now, now));
            added++;
        }
        return Task.FromResult(added);
    }

    public Task TouchAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        for (var i = 0; i < Terms.Count; i++)
        {
            if (ids.Contains(Terms[i].Id))
                Terms[i] = Terms[i] with { LastSeen = _clock.GetUtcNow() };
        }
        return Task.CompletedTask;
    }

    public Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Require();
        return Task.FromResult(Terms.RemoveAll(t => t.Id == id) > 0);
    }

    public Task<int> RemoveUnseenBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default) =>
        Task.FromResult(Terms.RemoveAll(t => t.LastSeen < cutoff));

    private void Require()
    {
        if (!Allowed)
            throw new UnauthorizedAccessException("Diese Rolle besitzt keinen Schlüssel (Test).");
    }
}
