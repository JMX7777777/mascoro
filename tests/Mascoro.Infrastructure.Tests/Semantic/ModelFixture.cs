using Mascoro.Infrastructure.Semantic;

namespace Mascoro.Infrastructure.Tests.Semantic;

/// <summary>Ort des heruntergeladenen Erkennungsmodells (scripts/download-models.*). Tests der Kategorie „Model“ brauchen es.</summary>
internal static class ModelFixture
{
    public static string Directory => NerModelFiles.DefaultDirectory();
}
