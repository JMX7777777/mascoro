namespace Mascoro.Integration.Tests.Generalization;

/// <summary>
/// Phase 21 Prüfkatalog V1: Sätze mit Haustiernamen und seltenen Hobbys (⟦Wert|erwartete Bezeichnung⟧) und saubere Sätze mit Fallen.
/// Geschrieben VOR jeder Messung — nicht an die Erkennung anpassen. Alle Namen erfunden.
/// </summary>
internal static class HobbyPetCatalog
{
    public static readonly string[] German =
    [
        "Unser Hund ⟦Bello|Haustier⟧ hat sich am Zaun verletzt.",
        "Meine Katze ⟦Minka|Haustier⟧ frisst seit Tagen nicht.",
        "Er verbringt jedes Wochenende mit der ⟦Falknerei|Tierhobby⟧.",
        "Ihr Pferd ⟦Sternchen|Haustier⟧ steht im Stall am Ortsrand.",
        "Seit der Rente widmet er sich der ⟦Imkerei|Tierhobby⟧.",
        "Sie trainiert dreimal pro Woche ⟦Bogenschießen|Sporthobby⟧.",
        "Mein Kater heißt ⟦Felix|Haustier⟧ und ist sehr scheu.",
        "Abends spielt er ⟦Dudelsack|Musikhobby⟧ im Garten.",
        "Sein Hobby ist ⟦Amateurfunk|Technikhobby⟧, das Rufzeichen kennt jeder.",
        "Unsere Hündin ⟦Luna|Haustier⟧ bekommt Welpen.",
        "Die ⟦Höhlenforschung|Naturhobby⟧ hat ihn bis nach Slowenien geführt.",
        "Im Keller steht seine ⟦Modelleisenbahn|Technikhobby⟧.",
        "Ein Kaninchen namens ⟦Hoppel|Haustier⟧ lebt bei uns im Garten.",
        "Sie hat das ⟦Klöppeln|Handwerkshobby⟧ von ihrer Großmutter gelernt.",
        "Mein Wellensittich ⟦Pieps|Haustier⟧ kann sprechen.",
        "Er betreibt ⟦Taubenzucht|Tierhobby⟧ auf dem Dachboden.",
        "Ihre ⟦Briefmarkensammlung|Sammelhobby⟧ ist viel wert.",
        "Unser Schäferhund ⟦Rex|Haustier⟧ bewacht den Hof.",
        "Am Wochenende geht sie zum ⟦Fechten|Sporthobby⟧.",
        "Er hat ⟦Kalligrafie|Kunsthobby⟧ in einem Kurs gelernt.",
    ];

    public static readonly string[] English =
    [
        "Our dog ⟦Buster|Pet⟧ hurt his paw.",
        "My cat is called ⟦Whiskers|Pet⟧ and hates the vet.",
        "He spends every weekend on ⟦falconry|Animal hobby⟧.",
        "Her horse ⟦Thunder|Pet⟧ is kept at a livery yard.",
        "Since retiring he has taken up ⟦beekeeping|Animal hobby⟧.",
        "She practises ⟦archery|Sports hobby⟧ three times a week.",
        "His hobby is ⟦ham radio|Tech hobby⟧.",
        "A rabbit named ⟦Clover|Pet⟧ lives in our garden.",
        "They met through ⟦bookbinding|Craft hobby⟧ classes.",
        "My parrot ⟦Polly|Pet⟧ can whistle.",
    ];

    public static readonly string[] Clean =
    [
        "Der Hund bellt die ganze Nacht.",
        "Wir geben dem Hund Futter.",
        "Er führt den Hund Gassi.",
        "Am Samstag spielt er Fußball.",
        "Beim Lesen und Wandern entspannt sie.",
        "Wir halten den Gegner in Schach.",
        "Der Imker hat Honig geliefert.",
        "Sie geht gern schwimmen und Rad fahren.",
        "Die Katze liegt auf dem Sofa.",
        "Das Pferd frisst Heu.",
        "Tennis und Turnen sind beliebt.",
        "Der Tierarzt hat die Impfung gegeben.",
        "Meine Katze Angst vor Gewitter? Nein.",
        "Unser Hund. Bello heißt der Nachbarhund.",
        "Er kocht gern und backt Brot.",
        "Die Stadtwerke haben die Leitung gesperrt.",
        "Der Elektriker kam am Montag.",
        "Sie hört gern Musik und tanzt.",
        "Er sammelt Erfahrung im Vertrieb.",
        "Die Brücke wurde gesperrt.",
        "The dog barks all night.",
        "I walk my dog every day.",
        "He plays football on Saturdays.",
        "She likes reading and hiking.",
        "The bridge was closed.",
        "My cat. Tom is my brother.",
        "We feed the horse hay.",
        "He enjoys cooking and gardening.",
        "The electrician came on Monday.",
        "She listens to music.",
    ];
}
