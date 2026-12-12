using System.Text.RegularExpressions;

namespace Mascoro.Infrastructure.Detection;

/// <summary>
/// Verweise auf öffentliche Regelwerke und Normen („DVGW G 260“, „W 400-1“, „GW 301“, „DIN EN 1555-2“).
/// Sie sind nicht personen- oder anlagenbezogen und die KI braucht sie im Klartext. Deshalb werden sie
/// erkannt (Audit, <see cref="DvgwEngine.FindRulesetReferences"/>) und vor anderen Erkennern geschützt —
/// sonst könnte z. B. „G 1000“ als Seriennummer oder „1555-2“ als Telefonnummer gelten.
/// </summary>
internal static class ReferenceSpans
{
    // DVGW-Regelwerk: G/W/GW + Nummer, optional Teil („-1“) und Ausgabe-Zusatz („-A2“), optional „(A)“/„(M)“.
    internal static readonly Regex Dvgw = Patterns.Create(
        @"(?<![\p{L}\p{N}-])(?:DVGW[- ](?:(?:Arbeitsblatt|Merkblatt|Hinweis|Regelwerk)\s)?)?" +
        @"(?<code>(?:GW|G|W)\s\d{1,4}(?:-\d{1,2})?(?:-[A-Z]\d)?)(?:\s?\((?:A|M|P|H|E)\))?(?![\p{L}\p{N}]|-\d)");

    private static readonly Regex Norms = Patterns.Create(
        @"(?<![\p{L}\p{N}])(?:DIN|EN|ISO|IEC|VDE|VDI|DVS|TRGI|TRF|TRBS|TRGS|AVBWasserV|NDAV)(?:[ /](?:EN|ISO|IEC|VDE|TS|SPEC))*\s?\d{1,5}(?:[-:]\d{1,4})*(?:-[A-Z]\d)?(?![\p{L}\p{N}])");

    // Paragrafenverweise: „§ 16 BetrSichV“, „Art. 6 Abs. 1 DSGVO“
    private static readonly Regex Paragraphs = Patterns.Create(
        @"(?:§§?|Art\.|Artikel)\s?\d{1,4}[a-z]?(?:\s(?:Abs\.|Absatz)\s?\d{1,3})?(?:\s(?:S\.|Satz)\s?\d{1,2})?(?:\s(?:Nr\.)\s?\d{1,3})?(?:\slit\.\s?[a-z])?");

    public static IEnumerable<(int Start, int End)> Find(string text)
    {
        foreach (var regex in new[] { Dvgw, Norms, Paragraphs })
        {
            foreach (Match m in regex.Matches(text))
                yield return (m.Index, m.Index + m.Length);
        }
    }
}
