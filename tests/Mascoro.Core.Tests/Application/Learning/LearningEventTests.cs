using FluentAssertions;
using Mascoro.Application.Common;
using Xunit;

namespace Mascoro.Core.Tests.Application.Learning;

/// <summary>Phase 15d: Lernen und Vergessen stehen im Audit-Log — feste Nummern, weil das Log sie dauerhaft speichert.</summary>
public sealed class LearningEventTests
{
    [Fact]
    public void Learning_events_have_fixed_numbers()
    {
        ((int)AuditEventType.TermLearned).Should().Be(56);
        ((int)AuditEventType.TermForgotten).Should().Be(57);
    }
}
