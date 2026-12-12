using FluentAssertions;
using Mascoro.Application.Audit;
using Mascoro.Application.Common;
using Mascoro.Application.Sessions;
using Mascoro.Application.Settings;
using Mascoro.Core.Domain;
using Mascoro.Presentation.Tests.Texts;
using Microsoft.Extensions.Time.Testing;

namespace Mascoro.Presentation.Tests;

/// <summary>Phase 16 — das Protokoll zeigt seine (deutsch gespeicherten) Details auf der englischen Oberfläche englisch.</summary>
[Collection(nameof(LanguageCollection))]
public sealed class AuditViewModelLanguageTests : IDisposable
{
    private readonly FakeAuditLog _audit = new();

    public void Dispose() => Localization.Apply(AppLanguages.German);

    private async Task<AuditViewModel> LoadedPage()
    {
        _audit.Entries.Add(new AuditEntry(Guid.NewGuid(), new DateTimeOffset(2026, 12, 4, 9, 30, 0, TimeSpan.Zero),
            AuditEventType.SessionExpired, "op.yilmaz", null, "Rolle=Operator; Grund=abgemeldet", null, "h"));
        var page = new AuditViewModel(new FakeSession(new CurrentUser("admin.krause", UserRole.Admin), new FakeAuth()), _audit, _audit, new FakeDialogs(),
            new FakeTimeProvider(new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero)));
        await page.LoadCommand.ExecuteAsync(null);
        return page;
    }

    [Fact]
    public async Task Details_are_english_on_the_english_screen()
    {
        Localization.Apply(AppLanguages.English);

        var page = await LoadedPage();

        page.Entries.Single().Details.Should().Be("Role=Editor; Reason=signed out");
    }

    [Fact]
    public async Task Details_stay_german_on_the_german_screen()
    {
        var page = await LoadedPage();

        page.Entries.Single().Details.Should().Contain("Grund=abgemeldet").And.NotContain("Reason");
    }
}
