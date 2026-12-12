using System.Text.RegularExpressions;
using FluentAssertions;

namespace Mascoro.Integration.Tests;

/// <summary>
/// Phase 15 — Wache für die Veröffentlichung auf GitHub: kein alter Produktname, keine persönlichen Pfade, keine echten
/// Mail-Adressen, keine Zertifizierungs-Behauptungen. Die verbotenen Wörter werden aus Teilen zusammengesetzt, damit diese Datei
/// sich nicht selbst meldet (sie ist zusätzlich ausgenommen).
/// </summary>
public sealed class PublishReadinessTests
{
    private static readonly string[] Extensions =
        [".cs", ".axaml", ".csproj", ".sln", ".md", ".json", ".ps1", ".sh", ".manifest", ".props", ".html", ".py", ".txt", ".iss", ".yml"];

    private static readonly HashSet<string> SkippedDirectories = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj", "artifacts", "TestResults", ".superpowers", ".vs", ".git" };   // wie .gitignore

    // Alte Namen: bis Phase 14 und bis Phase 15g (der zweite war schon vergeben — gleiche Funktion bei einem anderen Anbieter).
    private static readonly string[] OldNames = ["AI" + "PG", "Para" + "vent"];

    private static readonly Regex OldNamePattern = new(string.Join('|', OldNames), RegexOptions.IgnoreCase);

    private static IEnumerable<string> Files()
    {
        var root = RepositoryRoot.Find();
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            foreach (var sub in Directory.EnumerateDirectories(directory))
                if (!SkippedDirectories.Contains(Path.GetFileName(sub)))
                    pending.Push(sub);
            foreach (var file in Directory.EnumerateFiles(directory))
            {
                var name = Path.GetFileName(file);
                if (name is "CLAUDE.md" or "PublishReadinessTests.cs")   // CLAUDE.md wird vor dem Upload eigens bereinigt (Plan 15g)
                    continue;
                if (Extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                    yield return file;
            }
        }
    }

    private static List<string> Hits(Regex pattern)
    {
        var root = RepositoryRoot.Find();
        var hits = new List<string>();
        foreach (var file in Files())
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
                if (pattern.IsMatch(lines[i]))
                    hits.Add($"{Path.GetRelativePath(root, file)}:{i + 1}");
        }
        return hits;
    }

    private static void ShouldFindNothing(Regex pattern, string because)
    {
        var hits = Hits(pattern);
        hits.Should().BeEmpty($"{because} — {hits.Count} Fundstellen, z. B.:{Environment.NewLine}{string.Join(Environment.NewLine, hits.Take(20))}");
    }

    [Fact]
    public void No_old_product_name_remains() =>
        ShouldFindNothing(OldNamePattern, "das Programm heißt jetzt Mascoro");

    [Fact]
    public void No_file_or_folder_carries_an_old_product_name()
    {
        var root = RepositoryRoot.Find();
        var hits = new List<string>();
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            foreach (var sub in Directory.EnumerateDirectories(directory).Where(d => !SkippedDirectories.Contains(Path.GetFileName(d))))
            {
                pending.Push(sub);
                if (OldNamePattern.IsMatch(Path.GetFileName(sub)))
                    hits.Add(Path.GetRelativePath(root, sub));
            }
            hits.AddRange(Directory.EnumerateFiles(directory).Where(f => OldNamePattern.IsMatch(Path.GetFileName(f))).Select(f => Path.GetRelativePath(root, f)));
        }

        hits.Should().BeEmpty("Projekte, Bilder und Pläne tragen den neuen Namen");
    }

    [Fact]
    public void No_first_name_of_the_owner_remains() =>
        // Im öffentlichen Repo steht der GitHub-Name (JMX), nicht der Vorname — aus Teilen gebaut, damit diese Datei sich nicht meldet.
        ShouldFindNothing(new Regex(@"\b" + "Ji" + @"ms?\b"), "nichts Persönliches im öffentlichen Repo");

    [Fact]
    public void No_personal_paths_remain() =>
        // Erfundene Testbenutzer (Tests prüfen, dass Mascoro solche Pfade aus Dokumenten entfernt) sind erlaubt.
        ShouldFindNothing(new Regex(@"[A-Za-z]:\\+Users\\+(?!(geheim|erika\.pruefer|…)\\)[^\\\s<>""`]+|/home/(?!runner/)[a-z][a-z0-9_-]*/|/mnt/c/Users/"),
            "persönliche Pfade gehören nicht ins öffentliche Repo");

    [Fact]
    public void No_freemail_addresses_remain() =>
        ShouldFindNothing(new Regex(@"@(gmail|googlemail|gmx|web|outlook|hotmail|live|yahoo|icloud|t-online)\.", RegexOptions.IgnoreCase),
            "Testdaten nutzen nur erfundene Domains");

    [Fact]
    public void No_certification_claims_remain() =>
        ShouldFindNothing(new Regex("DV" + "GW-(konform|zertifiziert)", RegexOptions.IgnoreCase),
            "Mascoro behauptet keine Zertifizierung");

    [Fact]
    public void Default_vault_folder_is_named_mascoro()
    {
        var path = Mascoro.Security.Sessions.VaultLocation.Default().Path;

        path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Should().Contain("Mascoro");
        path.Should().EndWith(Path.Combine("vault", "vault.db"));
    }
}
