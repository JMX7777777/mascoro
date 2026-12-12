using Mascoro.Core.Domain;
using FluentAssertions;

namespace Mascoro.Core.Tests.Domain;

public sealed class PrivacyRiskTests
{
    [Fact]
    public void Valid_risk_keeps_its_values()
    {
        var risk = new PrivacyRisk(PrivacyRiskKind.SpecialCategory, 4, 16, "Gesundheitsangabe");

        (risk.Kind, risk.StartIndex, risk.EndIndex, risk.Explanation).Should().Be((PrivacyRiskKind.SpecialCategory, 4, 16, "Gesundheitsangabe"));
    }

    [Theory]
    [InlineData(-1, 3, "x")]
    [InlineData(5, 5, "x")]
    [InlineData(0, 3, " ")]
    public void Invalid_risk_is_rejected(int start, int end, string explanation)
    {
        var act = () => new PrivacyRisk(PrivacyRiskKind.Location, start, end, explanation);

        act.Should().Throw<ArgumentException>();
    }
}
