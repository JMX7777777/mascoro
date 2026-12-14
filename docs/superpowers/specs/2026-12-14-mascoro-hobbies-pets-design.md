# Phase 21 — Hobbys und Haustiere vergröbern (Version 1.6.0)

## Warum

Offen ist P21: Hobbys, Haustiere und Erlebnisse erkennt Mascoro nicht. Zusammen mit Ort und Beruf machen sie einen Menschen oft
wiedererkennbar („der Imker aus Visselhövede mit dem Hund Bello“). Heute steht dazu nur ein Hinweis im Handbuch.

## Ziel

- Haustiernamen werden ersetzt: „unser Kater Moritz“ → „unser Kater [Haustier 1 · K7Q2]“.
- Seltene Hobbys werden zu ihrer Gruppe: „Falknerei“ → „[Tierhobby 1 · K7Q2]“, „Bogenschießen“ → „[Sporthobby 1 · K7Q2]“.
- Häufige Hobbys (Fußball, Lesen, Wandern) bleiben stehen.
- Beim Zurückholen kommt das Original wieder.

## Nicht-Ziele

- Erlebnisse als eigene Art: Ihr verräterischer Teil ist Ort und Datum, die schon vergröbert werden („Marathon in Berlin am
  3. Mai 2025“ → Ort + Datum grob, „Marathon“ allein bleibt).
- Kein eigenes KI-Modell (kein Training, kein Server).
- Keine Sprachen außer Deutsch und Englisch.

## Anti-Ziele

- Allgemeine Wörter verfälschen: „der Hund bellt“, „Lesen und Schreiben“, „ein Pferd kaufen“ bleiben stehen.
- Häufige Hobbys ersetzen und damit der KI den Zusammenhang nehmen.

## Ansätze (besprochen mit JMX, 2026-12-14)

1. **Wortlisten + Hinweiswörter** (wie Berufe und Organisationen) — **gewählt**, ergänzt um Treffer des vorhandenen Modells.
2. Nur das vorhandene Modell — erkennt keine Hobbys.
3. Eigenes Modell trainieren (z. B. auf Kaggle) — teuer, Nutzen ungewiss; erst, wenn 1 nachweislich nicht reicht.

**Entscheidung JMX:** Mascoro ändert selbst (nicht nur Hinweis): Haustiernamen immer, seltene Hobbys zur Gruppe, häufige bleiben.

## Regeln

- **Haustier**: Tierwort + Name mit großem Anfangsbuchstaben direkt dahinter („Hund Bello“, „Hündin Luna“, „Kater Moritz“,
  „Pferd Sternchen“; englisch „dog Max“, „cat Luna“), auch „mein Hund heißt Bello“ / „my dog is called Max“.
  Ersetzt wird nur der Name; das Tierwort bleibt (verrät wenig, hilft der KI). Bezeichnung „Haustier“ / „Pet“.
  Ein Name, den das Modell schon als Person geschützt hat, bleibt geschützt (Schon Geschütztes wird nie angefasst).
  Kein Name dahinter („der Hund bellt“) → nichts.
- **Hobby**: eigene Liste mit Gruppe und häufig/selten. Gruppen (DE/EN): Sporthobby, Tierhobby, Handwerkshobby, Musikhobby,
  Sammelhobby, Naturhobby, Technikhobby, Kunsthobby, Spielhobby.
  - **Häufig** = von mindestens 1 % der Menschen in Deutschland ausgeübt (≈ 800 000). Dann gibt es selbst in einer Kleinstadt mit
    10 000 Einwohnern rund 100 davon — das Hobby verrät niemanden. Häufige Einträge brauchen eine Quelle (z. B. DOSB-Bestandserhebung
    für Sportarten, Umfragen zur Freizeit); ohne Beleg gilt ein Hobby als selten.
  - Nur seltene Hobbys werden vergröbert. Nur ganze Wörter, auch Wortformen („Imker“, „Imkerei“, „imkert“ nicht).
  - Mehrdeutige Wörter (z. B. „Schach“ als Spiel vs. Redewendung „in Schach halten“) nur, wenn sie eindeutig sind; sonst fehlen sie.
- **Vorrang** bei Überlappung: Organisation, Haustier, Ort, Datum, Beruf, Hobby (Haustier vor Ort: hält das Modell „Bello“ für
  einen Ort, gewinnt das klare Muster „Hund + Name“).
- **Stufen** wie Phase 19: Normal = Vorschlag auf der Karte „vergröbern?“, Streng/Höchste = automatisch.
- **Markierung**: neue Typen `Pet`, `Hobby`; Bezeichnung höchstens 5 Wörter.

## Messen

Prüfkatalog (vor der Feinabstimmung geschrieben, danach nicht angepasst): Sätze mit Haustieren und seltenen Hobbys (Deutsch, Englisch)
und saubere Sätze mit Fallen („der Hund bellt“, „beim Lesen“, „Fußball am Samstag“, „in Schach halten“). Gemessen: Anteil gefunden,
richtige Gruppe, Fehlgriffe (Ziel 0), Zusatzzeit. Grenzen = gemessener Wert.

## Handbuch

Der Satz „Hobbys, Haustiere und Erlebnisse erkennt es nicht“ wird ersetzt: Haustiernamen und seltene Hobbys vergröbert Mascoro;
Erlebnisse nur über Ort und Datum — Besonderes („der einzige Mann, der den Ärmelkanal durchschwommen hat“) selbst schützen.

## Dem Bauenden überlassen

Genaue Tier- und Hobbywörter, Form der Belege für häufige Hobbys, Satzbau des Prüfkatalogs.

## Entscheidungen von Claude

- Grenze „häufig“ = 1 % der Bevölkerung (Begründung oben); sie folgt derselben Idee wie die Mindestens-5-Regel bei Orten.
- Tierart bleibt sichtbar, nur der Name wird ersetzt.
- Erlebnisse ohne eigene Erkennung (siehe Nicht-Ziele).
