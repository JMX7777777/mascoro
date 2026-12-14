namespace Mascoro.Integration.Tests.Generalization;

/// <summary>
/// Phase 20 Prüfkatalog V1: Sätze mit Organisationen (⟦Name|erwartete Art⟧) und saubere Sätze mit Fallen.
/// Geschrieben VOR jeder Feinabstimmung — nicht an die Erkennung anpassen. Alle Namen erfunden oder öffentlich bekannte Einrichtungen.
/// </summary>
internal static class OrganisationCatalog
{
    public static readonly string[] German =
    [
        "Die ⟦Stadtwerke Celle|Energieversorger⟧ haben die Leitung gesperrt.",
        "Der Patient liegt im ⟦Klinikum Lüneburg|Krankenhaus⟧.",
        "Die Rechnung kam von der ⟦Elektro Hansen GmbH|Handwerksbetrieb⟧.",
        "Er arbeitet bei der ⟦Sparkasse Göttingen|Bank⟧.",
        "Der ⟦Wasserverband Peine|Wasserversorger⟧ meldet einen Rohrbruch.",
        "Sie studiert an der ⟦Universität Bielefeld|Hochschule⟧.",
        "Die Kinder gehen in die ⟦Grundschule Visselhövede|Schule⟧.",
        "Das ⟦Landratsamt Bad Tölz|Behörde⟧ hat den Antrag abgelehnt.",
        "Der ⟦TSV Rotenburg|Verein⟧ sucht neue Mitglieder.",
        "Die ⟦Bäckerei Krüger|Handwerksbetrieb⟧ liefert jeden Morgen.",
        "Die ⟦Üstra Hannoversche Verkehrsbetriebe|Verkehrsbetrieb⟧ fahren wieder.",
        "Am ⟦Flughafen Düsseldorf|Flughafen⟧ wurde der Koffer gefunden.",
        "Die ⟦Stadtwerke Uelzen|Energieversorger⟧ erhöhen die Preise.",
        "Ihr Vater ist Patient im ⟦Krankenhaus Buchholz|Krankenhaus⟧.",
        "Die ⟦Volksbank Lüneburger Heide|Bank⟧ hat den Kredit bewilligt.",
        "Die ⟦Kita Sonnenschein|Kindertagesstätte⟧ bleibt am Freitag geschlossen.",
        "Er hat die ⟦Dachdeckerei Meyer|Handwerksbetrieb⟧ beauftragt.",
        "Die ⟦Stadtverwaltung Soltau|Behörde⟧ prüft den Bauantrag.",
        "Sie ist im ⟦Seniorenheim Haus Linde|Pflegeeinrichtung⟧ untergebracht.",
        "Die ⟦Hochschule Hannover|Hochschule⟧ bietet den Kurs an.",
        "Die ⟦Stadtwerke Verden|Energieversorger⟧ tauschen den Zähler.",
        "Die ⟦Apotheke am Markt|Geschäft⟧ hat Notdienst.",
        "Das ⟦Finanzamt Celle|Behörde⟧ verlangt Unterlagen.",
        "Die ⟦Hansen Logistik GmbH|Unternehmen⟧ hat gekündigt.",
        "Er spielt im ⟦SV Werder Bremen|Verein⟧.",
        "Die ⟦Kreissparkasse Verden|Bank⟧ hat die Filiale geschlossen.",
        "Der ⟦Wasserbeschaffungsverband Harburg|Wasserversorger⟧ prüft die Leitung.",
        "Die ⟦Tischlerei Brandt|Handwerksbetrieb⟧ baut die Fenster ein.",
        "Sie arbeitet im ⟦Universitätsklinikum Göttingen|Krankenhaus⟧.",
        "Die ⟦AOK Niedersachsen|Versicherung⟧ zahlt die Behandlung.",
    ];

    public static readonly string[] English =
    [
        "The ⟦Celle Municipal Utilities|Energieversorger⟧ closed the main.",
        "The patient is at ⟦Lüneburg Hospital|Krankenhaus⟧.",
        "The invoice came from ⟦Hansen Electrical Ltd|Handwerksbetrieb⟧.",
        "He works for ⟦Barclays Bank|Bank⟧.",
        "She studies at the ⟦University of Göttingen|Hochschule⟧.",
        "The children attend ⟦Hillside Primary School|Schule⟧.",
        "The ⟦Leeds City Council|Behörde⟧ rejected the application.",
        "The ⟦Riverside Football Club|Verein⟧ is looking for members.",
        "The bag was found at ⟦Manchester Airport|Flughafen⟧.",
        "The ⟦Yorkshire Water|Wasserversorger⟧ reported a burst main.",
        "She lives at ⟦Oakwood Care Home|Pflegeeinrichtung⟧.",
        "The ⟦Greenway Bakery|Handwerksbetrieb⟧ delivers every morning.",
        "The ⟦Hansen Logistics Ltd|Unternehmen⟧ cancelled the contract.",
        "The ⟦Sunshine Nursery|Kindertagesstätte⟧ is closed on Friday.",
        "The ⟦Aviva Insurance|Versicherung⟧ paid the claim.",
    ];

    /// <summary>Saubere Sätze: hier darf keine Organisation vergröbert werden.</summary>
    public static readonly string[] Clean =
    [
        "Ich gehe morgen zur Bank.",
        "Sie liegt im Krankenhaus.",
        "Die Stadtwerke haben angerufen.",
        "Die Prüfung erfolgt nach DVGW-Arbeitsblatt G 459-1.",
        "Der TÜV hat die Anlage abgenommen.",
        "Die Feuerwehr war schnell vor Ort.",
        "Die Polizei nahm den Unfall auf.",
        "Die Schule beginnt um acht Uhr.",
        "Der Verein trifft sich am Montag.",
        "Bitte die Apotheke anrufen.",
        "Das Amt hat noch nicht geantwortet.",
        "Die Firma liefert am Dienstag.",
        "Die Leitung wurde nach DIN EN 805 geprüft.",
        "Der Kunde wünscht einen Rückruf.",
        "Das Wasser war klar und kalt.",
        "Die Pumpe wurde ausgetauscht.",
        "Wir brauchen mehr Personal im Sommer.",
        "Die Rechnung ist beglichen.",
        "Die Bundesnetzagentur veröffentlicht den Bericht.",
        "Das BSI warnt vor der Lücke.",
        "I am going to the bank tomorrow.",
        "She is in hospital.",
        "The council has not replied yet.",
        "The school starts at eight.",
        "The pump was replaced.",
        "The customer asked for a call back.",
        "The water was clear and cold.",
        "The club meets on Monday.",
        "Please call the pharmacy.",
        "The report is due on Friday.",
    ];
}
