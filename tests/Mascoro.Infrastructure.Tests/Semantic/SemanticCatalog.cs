namespace Mascoro.Infrastructure.Tests.Semantic;

/// <summary>
/// Prüfkatalog 3 — für die KI-Erkennung (Phase 8). Geschrieben, BEVOR die Nachfilter der KI-Fundstellen gebaut wurden,
/// und danach nicht mehr angepasst. Schwerpunkt: Namen, die die Regeln nicht finden können (kein „Herr“/„Kunde:“ davor,
/// nicht im Namensverzeichnis, ausländische Namen, Namen im Fließtext), und Fallen: Fachbegriffe, Einheiten und
/// Straßen, die nach Personen benannt sind — diese dürfen NICHT als Person gelten.
/// </summary>
public static class SemanticCatalog
{
    public static readonly string[] Samples =
    [
        "Die Abnahme übernimmt ⟦Person|Dragan Petrović⟧ vom Ingenieurbüro.",
        "⟦Person|Ingeborg Wesselmann⟧ hat den Zählerstand telefonisch durchgegeben.",
        "Laut ⟦Person|Bartholomäus Kirchhoff⟧ ist der Schacht seit Wochen überflutet.",
        "Rückmeldung bitte direkt an ⟦Person|Szymon Kaczmarek⟧.",
        "Die Schlüssel für die Station hat ⟦Person|Henrike Overbeck⟧.",
        "Nach dem Gespräch mit ⟦Person|Aylin Karakaya⟧ wurde die Sperrung aufgehoben.",
        "⟦Person|Wolfgang Tebbe⟧ und ⟦Person|Ludger Nienhaus⟧ prüfen morgen die Druckregelanlage.",
        "Die Beschwerde stammt von ⟦Person|Roswitha Brinkhoff⟧, die seit Tagen kein Warmwasser hat.",
        "Das Gutachten von Prof. ⟦Person|Ansgar Middendorf⟧ liegt bei.",
        "Unser neuer Kollege ⟦Person|Jonas Brüggemann⟧ startet am Montag in der Leitwarte.",
        "Grüße, ⟦Person|Magdalena⟧",
        "Bitte ⟦Person|Hinnerk Ahlers⟧ in Kopie setzen.",
        "Zeuge des Vorfalls war ⟦Person|Tomasz Wiśniewski⟧ aus dem Nachbarhaus.",
        "Die Rechnung ging versehentlich an ⟦Person|Gesine Hüsing⟧.",
        "⟦Person|Ole Jacobsen⟧ hat die Schieberkarte aktualisiert.",
        "Die Messung führte ⟦Person|Chiara Esposito⟧ mit dem neuen Gerät durch.",
        "Telefonat mit Hr. ⟦Person|Tjarks⟧: Termin bestätigt.",
        "Erstellt: ⟦Person|M. Uphoff⟧ / geprüft: ⟦Person|S. Reckers⟧",
        "Wie ⟦Person|Elfriede Bökamp⟧ uns mitteilte, riecht es im Treppenhaus nach Gas.",
        "Das Fahrzeug fuhr ⟦Person|Kai-Uwe Dierkes⟧.",
        "Auf Wunsch von ⟦Person|Rüdiger Stallmann⟧ wird der Zähler versetzt.",
        "Die Kündigung von ⟦Person|Agnieszka Dąbrowska⟧ ist eingegangen.",
        "⟦Person|Bernhard Schwietering⟧ (Netzmeister) war als Erster vor Ort.",
        "Freigabe erteilt durch Dr. ⟦Person|Hiltrud Ossenbrink⟧.",
        "Mit freundlichem Gruß ⟦Person|Volker Hölscher⟧ Abteilung Netzbau",
        "Die Fotos hat ⟦Person|Emre Yıldırım⟧ gemacht.",
        "⟦Person|Lieselotte Kampmann⟧ bittet um einen Termin nach 16 Uhr.",
        "Gemeldet von: ⟦Person|Arne Petersen⟧",
        "Übergabe der Bereitschaft von ⟦Person|Mirko Sander⟧ an ⟦Person|Detlef Görtz⟧.",
        "Die Eigentümerin, ⟦Person|Waltraud Feldkamp⟧, stimmt der Leitungsverlegung zu.",
    ];

    /// <summary>Texte ohne Personen — jede Person-Fundstelle hier ist ein Fehlalarm.</summary>
    public static readonly string[] Negatives =
    [
        "Der Druck wird in Pascal angegeben, die Temperatur in Kelvin.",
        "Das Bourdonrohr-Manometer zeigte 4 bar, das Venturi-Rohr wurde gereinigt.",
        "Koordinaten im Gauß-Krüger-System, Streifen 3.",
        "Der Bunsenbrenner im Labor wurde ersetzt.",
        "Die Wheatstone-Brücke dient zur Messung kleiner Widerstände.",
        "Mannesmann-Rohre aus den Sechzigern sind noch im Netz.",
        "Rohrnetz, Schieber und Hydranten wurden im Mai gespült.",
        "Gasgeruch im Keller – Ursache war ein undichter Hahn.",
        "Rückstau im Kanal nach Starkregen.",
        "Wasserhärte: 14 °dH, Härtebereich mittel.",
        "Der Diesel-Notstromaggregat lief beim Test 30 Minuten.",
        "Die Anlage nach Otto-Prinzip wurde stillgelegt.",
        "Gemäß Ohmschem Gesetz ergibt sich ein Widerstand von 12 Ohm.",
        "Absperrung durch Feuerwehr und Polizei.",
        "Kathodischer Korrosionsschutz: Schutzpotential −0,85 V.",
        "Frischwasser wird über die Hauptleitung eingespeist.",
        "Montag Frühschicht, Dienstag Spätschicht.",
        "Leckage an der Muffe, Dichtung erneuert.",
        "Stichprobe gemäß Arbeitsblatt, alles in Ordnung.",
        "Sehr geehrte Damen und Herren, anbei der Bericht.",
    ];
}
