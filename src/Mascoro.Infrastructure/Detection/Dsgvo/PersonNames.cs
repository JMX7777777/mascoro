namespace Mascoro.Infrastructure.Detection.Dsgvo;

/// <summary>
/// Namenslisten für die regelbasierte Namenserkennung (selbst zusammengestellt, keine Fremddaten).
/// Abdeckung: häufige Vornamen in Deutschland über alle Altersgruppen (Jahrgänge ca. 1940–2015) inkl. häufiger
/// Namen aus der Türkei, Polen, Russland/Ukraine, arabischen Ländern, Italien, Griechenland, dem Balkan.
/// Lücken schließt später das lokale KI-Modell (Phase 8).
/// </summary>
internal static class PersonNames
{
    /// <summary>Vornamen, die auch gewöhnliche Wörter sind — zählen nur mit Anrede oder bekanntem Nachnamen.</summary>
    public static readonly HashSet<string> AmbiguousFirstNames = new(StringComparer.Ordinal)
    {
        "August", "Ernst", "Frank", "Mark", "Max", "Kai", "Jan", "Heide", "Iris", "Linde", "Rosa", "Milan",
        "Gloria", "Fortuna", "Wolf", "Will", "Christ", "Florence", "Hope", "Sunny", "Hermann", "Otto", "Paris",
        "Viktoria", "Engel", "Amsel", "Marina", "Hagen", "Rosi", "Pascal",
    };

    public static readonly HashSet<string> FirstNames = new(StringComparer.Ordinal)
    {
        // ── deutsch, weiblich ──
        "Anna", "Anne", "Anja", "Andrea", "Angela", "Angelika", "Anke", "Annette", "Antje", "Astrid", "Barbara", "Gisela",
        "Beate", "Bettina", "Birgit", "Brigitte", "Britta", "Carina", "Carmen", "Carola", "Caroline", "Charlotte",
        "Christa", "Christel", "Christiane", "Christina", "Christine", "Claudia", "Cornelia", "Dagmar", "Daniela",
        "Doris", "Dorothea", "Edith", "Elfriede", "Elisabeth", "Elke", "Ella", "Emilia", "Emily", "Emma", "Erika",
        "Erna", "Eva", "Franziska", "Frieda", "Gabriele", "Gerda", "Gertrud", "Gisela", "Hanna", "Hannah", "Heike",
        "Helga", "Helene", "Hildegard", "Ilse", "Ines", "Ingeborg", "Ingrid", "Irene", "Irmgard", "Jana", "Janina",
        "Jasmin", "Jennifer", "Jessica", "Johanna", "Josefine", "Judith", "Julia", "Juliane", "Jutta", "Karin",
        "Katharina", "Kathrin", "Katja", "Katrin", "Kerstin", "Klara", "Clara", "Laura", "Lea", "Lena", "Lina",
        "Lisa", "Luisa", "Luise", "Maja", "Manuela", "Mareike", "Margarete", "Margit", "Maria", "Marie", "Marion",
        "Marlene", "Martina", "Melanie", "Mia", "Michaela", "Miriam", "Monika", "Nadine", "Nicole", "Nina", "Olivia",
        "Petra", "Renate", "Rita", "Ruth", "Sabine", "Sandra", "Sarah", "Sara", "Silke", "Silvia", "Simone",
        "Sophia", "Sophie", "Stefanie", "Stephanie", "Susanne", "Svenja", "Tanja", "Theresa", "Ulrike", "Ursula",
        "Ute", "Vanessa", "Vera", "Verena", "Waltraud", "Yvonne", "Annika", "Lara", "Leonie", "Paula",
        "Pia", "Ronja", "Tina", "Wiebke", "Heidi", "Hedwig", "Herta", "Hertha", "Inge", "Lieselotte", "Liselotte",
        "Marianne", "Rosemarie", "Ilona", "Gudrun", "Sigrid", "Edeltraud", "Gabi", "Sylvia", "Regina", "Rebecca",
        "Isabell", "Isabel", "Alina", "Amelie", "Antonia", "Elena", "Emely", "Finja", "Frida", "Greta", "Ida",
        "Jule", "Lotta", "Mathilda", "Merle", "Mila", "Nele", "Romy", "Stella", "Tabea", "Vivien", "Ina", "Kira",
        "Corinna", "Kristina", "Natascha", "Patricia", "Saskia", "Tatjana", "Bianca", "Diana", "Denise", "Doreen",
        "Mandy", "Peggy", "Ramona", "Steffi", "Sindy", "Jacqueline", "Chantal", "Sonja", "Fritz",
        "Monika", "Gerlinde", "Hannelore", "Roswitha", "Brunhilde", "Marlies", "Annegret", "Bärbel", "Dörte", "Elfi",
        "Friederike", "Gerti", "Gretel", "Irmtraud", "Karola", "Margot", "Marga", "Mechthild", "Sieglinde",
        "Trude", "Uschi", "Wilma", "Adelheid", "Agnes", "Alma", "Anneliese", "Berta", "Bernadette", "Dora", "Elsa",
        "Else", "Emmi", "Gertraud", "Hilde", "Inga", "Irma", "Käthe", "Lotte", "Magda", "Martha", "Minna", "Resi",
        "Theresia", "Thea", "Wanda", "Marita", "Rosemarie", "Edelgard", "Ingrid", "Henriette", "Mathilde", "Ottilie",

        // ── deutsch, männlich ──
        "Achim", "Adrian", "Alexander", "Alfred", "Andreas", "André", "Andre", "Armin", "Arne", "Arno", "Axel",
        "Benjamin", "Bernd", "Bernhard", "Björn", "Bodo", "Bruno", "Burkhard", "Carsten", "Christian", "Christoph",
        "Claus", "Daniel", "David", "Dennis", "Detlef", "Dieter", "Dietmar", "Dirk", "Dominik", "Eberhard", "Egon",
        "Elias", "Emil", "Erich", "Erik", "Erwin", "Fabian", "Felix", "Finn", "Florian", "Franz", "Friedrich",
        "Georg", "Gerd", "Gerhard", "Gernot", "Günter", "Günther", "Gustav", "Hans", "Harald", "Hartmut", "Heiko",
        "Heinrich", "Heinz", "Helmut", "Helmuth", "Henrik", "Henry", "Herbert", "Holger", "Horst", "Hubert", "Ingo",
        "Jakob", "Jannik", "Jens", "Joachim", "Jochen", "Johann", "Johannes", "Jonas", "Jörg", "Josef", "Joseph",
        "Julian", "Jürgen", "Karl", "Karsten", "Klaus", "Konrad", "Kurt", "Lars", "Leon", "Leonard", "Lothar",
        "Ludwig", "Lukas", "Lucas", "Lutz", "Manfred", "Manuel", "Marc", "Marcel", "Marco", "Marcus", "Markus",
        "Martin", "Matthias", "Maximilian", "Michael", "Moritz", "Nico", "Niklas", "Nils", "Norbert", "Olaf",
        "Oliver", "Oskar", "Patrick", "Paul", "Peter", "Philipp", "Rainer", "Ralf", "Ralph", "Reinhard",
        "Reinhold", "René", "Rene", "Richard", "Robert", "Roland", "Rolf", "Rudolf", "Rüdiger", "Sascha", "Sebastian",
        "Siegfried", "Simon", "Stefan", "Stephan", "Steffen", "Sven", "Thomas", "Thorsten", "Torsten", "Tim",
        "Timo", "Tobias", "Udo", "Ulrich", "Uwe", "Volker", "Walter", "Werner", "Wilhelm", "Wolfgang", "Ben",
        "Noah", "Luca", "Luka", "Henri", "Theo", "Anton", "Jonathan", "Vincent", "Mats", "Malte", "Hannes",
        "Ole", "Till", "Lennart", "Mirko", "Kevin", "Marvin", "Mario", "Ronny", "Enrico", "Silvio", "Mike",
        "Torben", "Hendrik", "Jannis", "Kilian", "Valentin", "Konstantin", "Gregor", "Wilfried", "Willi", "Willy",
        "Hugo", "Ewald", "Kuno", "Waldemar", "Edgar", "Eckhard", "Ottmar", "Hansjörg", "Gottfried", "Ferdinand",
        "Alois", "Eckart", "Friedhelm", "Gerold", "Heribert", "Hinrich", "Ingolf", "Jost", "Leo", "Ludger", "Raimund",
        "Reiner", "Rudi", "Sigmund", "Theodor", "Ulf", "Volkmar", "Wendelin", "Winfried", "Wolfram", "Ansgar", "Benno",
        "Clemens", "Detlev", "Eduard", "Elmar", "Erhard", "Falk", "Frieder", "Gunnar", "Guido", "Harro", "Henning",
        "Herwig", "Lambert", "Meinolf", "Nikolaus", "Otmar", "Siegmar", "Thilo", "Tilo", "Ulli", "Veit", "Wigbert",
        "Dittmar", "Hartwig", "Helge", "Knut", "Malte", "Okke", "Sönke", "Hauke", "Jörn", "Kay", "Mathias", "Wilfred",

        // ── türkisch ──
        "Ahmet", "Ali", "Ayşe", "Ayse", "Burak", "Cem", "Deniz", "Elif", "Emine", "Emre", "Esra", "Fatma", "Hakan",
        "Hasan", "Hatice", "Hüseyin", "Ibrahim", "İbrahim", "Kemal", "Leyla", "Mehmet", "Melek", "Mert", "Murat",
        "Mustafa", "Ömer", "Osman", "Özlem", "Recep", "Selin", "Serkan", "Sibel", "Tuncay", "Volkan", "Yasemin",
        "Yusuf", "Zeynep", "Kübra", "Merve", "Büşra", "Tülay", "Gül", "Gülsen", "Erkan", "Orhan", "Erdal",

        // ── arabisch / persisch ──
        "Ahmad", "Ahmed", "Amira", "Fatima", "Hamid", "Hassan", "Karim", "Khaled", "Khalid", "Mahmoud", "Mohamed",
        "Mohammed", "Mohammad", "Muhammad", "Nour", "Omar", "Rania", "Reza", "Said", "Samir", "Tarek", "Yasmin",
        "Youssef", "Zainab", "Aisha", "Layla", "Hussein", "Ali-Reza",

        // ── polnisch ──
        "Agnieszka", "Anita", "Beata", "Dariusz", "Ewa", "Grzegorz", "Jacek", "Jakub", "Joanna", "Katarzyna",
        "Krzysztof", "Łukasz", "Lukasz", "Magdalena", "Małgorzata", "Malgorzata", "Marek", "Mariusz", "Paweł",
        "Pawel", "Piotr", "Tomasz", "Wojciech", "Zbigniew", "Bartosz", "Kamil", "Dorota", "Renata", "Halina",

        // ── russisch / ukrainisch ──
        "Alexej", "Andrej", "Anastasia", "Dmitri", "Dmitrij", "Galina", "Igor", "Irina", "Iwan", "Ivan", "Jelena",
        "Juri", "Larissa", "Ljudmila", "Natalia", "Natalja", "Nikolai", "Oleg", "Olga", "Sergej", "Sergei",
        "Swetlana", "Svetlana", "Viktor", "Wladimir", "Vladimir", "Valentina", "Walentina", "Oksana", "Taras",
        "Bogdan", "Mykola", "Yulia", "Julija",

        // ── italienisch / spanisch / portugiesisch ──
        "Alessandro", "Alessia", "Antonio", "Francesca", "Francesco", "Giovanni", "Giulia", "Giuseppe", "Luigi",
        "Matteo", "Salvatore", "Vincenzo", "Carlos", "José", "Jose", "Juan", "Pedro", "Miguel", "Ana", "Joao",
        "João", "Rosaria", "Pietro", "Lorenzo",

        // ── griechisch / Balkan ──
        "Dimitrios", "Georgios", "Konstantinos", "Nikolaos", "Eleni", "Sofia", "Goran", "Dragan", "Zoran",
        "Ivana", "Jovana", "Marija", "Nenad", "Dejan", "Mirela", "Edin", "Emir", "Amra", "Senad", "Adnan",
    };

    public static readonly HashSet<string> Surnames = new(StringComparer.Ordinal)
    {
        "Müller", "Schmidt", "Schneider", "Fischer", "Weber", "Meyer", "Meier", "Maier", "Mayer", "Wagner", "Becker",
        "Schulz", "Hoffmann", "Hofmann", "Schäfer", "Koch", "Bauer", "Richter", "Klein", "Wolf", "Schröder", "Neumann",
        "Schwarz", "Zimmermann", "Braun", "Krüger", "Hartmann", "Lange", "Schmitt", "Werner", "Schmitz", "Krause",
        "Lehmann", "Schmid", "Schulze", "Köhler", "Herrmann", "König", "Walter", "Huber", "Kaiser", "Fuchs",
        "Peters", "Lang", "Scholz", "Möller", "Weiß", "Weiss", "Jung", "Hahn", "Schubert", "Vogel", "Friedrich",
        "Keller", "Günther", "Frank", "Berger", "Winkler", "Roth", "Beck", "Lorenz", "Baumann", "Franke", "Albrecht",
        "Schuster", "Simon", "Ludwig", "Böhm", "Winter", "Kraus", "Martin", "Schumacher", "Krämer", "Vogt", "Stein",
        "Jäger", "Otto", "Sommer", "Groß", "Seidel", "Heinrich", "Brandt", "Haas", "Schreiber", "Graf", "Schulte",
        "Dietrich", "Ziegler", "Kuhn", "Kühn", "Pohl", "Engel", "Horn", "Busch", "Bergmann", "Thomas", "Voigt",
        "Sauer", "Arnold", "Wolff", "Pfeiffer", "Brinkmann", "Lindner", "Ernst", "Hesse", "Kramer", "Kremer",
        "Fiedler", "Kühne", "Paul", "Wendt", "Böttcher", "Hübner", "Jansen", "Janssen", "Dreyer", "Ebert", "Thiel",
        "Wirth", "Kunz", "Kolb", "Brand", "Hermann", "Marx", "Petersen", "Nowak", "Kowalski", "Kowalczyk",
        "Wiśniewski", "Lewandowski", "Kamiński", "Wójcik", "Yılmaz", "Yilmaz", "Kaya", "Demir", "Şahin", "Sahin",
        "Çelik", "Celik", "Yıldız", "Yildiz", "Öztürk", "Özdemir", "Aydın", "Aydin", "Arslan", "Doğan", "Dogan",
        "Kılıç", "Kilic", "Aslan", "Polat", "Nguyen", "Tran", "Pham", "Ivanov", "Iwanow", "Smirnov", "Petrov",
        "Popov", "Hassan", "Rossi", "Russo", "Ferrari", "Esposito", "Bianchi", "Romano", "Papadopoulos",
        "Jovanović", "Petrović", "Nikolić", "Horvat", "Meißner", "Schütz", "Seifert", "Vogel", "Ritter", "Kaufmann",
        "Lindqvist", "Mustermann", "Musterfrau", "Hansen", "Nielsen", "Behrens", "Bock", "Bach", "Kirchner", "Witt", "Kruse", "Busse",
    };

    /// <summary>
    /// Nachnamen, die zugleich gewöhnliche Wörter sind (Koch, Bauer, Fischer, Keller …). Sie zählen allein
    /// stehend nicht als Name — nur mit Vorname, Anrede oder Stichwort.
    /// </summary>
    public static readonly HashSet<string> SurnamesThatAreWords = new(StringComparer.Ordinal)
    {
        "Koch", "Bauer", "Fischer", "Richter", "Wolf", "Schneider", "Jung", "Lang", "Lange", "Klein", "Groß", "Braun",
        "Schwarz", "Winter", "Sommer", "Engel", "Horn", "Busch", "Stein", "Graf", "Kaiser", "König", "Vogel", "Fuchs",
        "Hahn", "Roth", "Brand", "Keller", "Weiß", "Weiss", "Kraus", "Sauer", "Bach", "Bock", "Ritter", "Kaufmann",
        "Jäger", "Schuster", "Schreiber", "Meister", "Schütz", "Hesse", "Witt", "Marx", "Frank", "Ernst", "Otto",
        "Paul", "Thomas", "Simon", "Martin", "Peters", "Werner", "Walter", "Hermann", "Ludwig", "Friedrich",
        "Heinrich", "Arnold", "Albrecht", "Lorenz", "Dietrich", "Günther", "Becker", "Müller", "Weber", "Wagner",
        "Hoffmann", "Krämer", "Kramer", "Berger", "Pohl", "Beck", "Kühne", "Busse", "Kruse", "Hansen", "Martin",
    };

    /// <summary>Allein stehender, eindeutiger Nachname aus der Liste („Rücksprache mit Kowalczyk“).</summary>
    public static bool IsDistinctiveSurname(string token) =>
        Surnames.Contains(token) && !SurnamesThatAreWords.Contains(token) && !FirstNames.Contains(token);

    /// <summary>Großgeschriebene Wörter, die nach einem Vornamen kein Nachname sind.</summary>
    public static readonly HashSet<string> NotASurname = new(StringComparer.Ordinal)
    {
        "Tel", "Telefon", "Fax", "Mobil", "Handy", "Mail", "Email", "GmbH", "AG", "KG", "Co", "Straße", "Str",
        "Weg", "Platz", "Allee", "Station", "Anlage", "Netz", "Stadtwerke", "Abteilung", "Team", "Bericht",
        "Prüfung", "Kunde", "Kundin", "Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag",
        "Sonntag", "Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober",
        "November", "Dezember", "Uhr", "Nr", "Seite", "Herr", "Frau", "Dr", "Prof", "Ing", "Und", "Oder",
        "Der", "Die", "Das", "Den", "Dem", "Des", "Ein", "Eine", "Mit", "Von", "Für", "Bei", "Im", "Am", "An",
        "Auf", "In", "Zu", "Zum", "Zur", "Nach", "Bitte", "Danke", "Gruß", "Grüße", "Leiter", "Leiterin",
        "Netzmeister", "Netzmeisterin", "Sachverständiger", "Bereitschaftsdienst", "Durchwahl", "Hallo",
        "Ihr", "Ihre", "Sie", "Wir", "Er", "Es", "Mitarbeiter", "Mitarbeiterin", "Kollege", "Kollegin",
    };

    /// <summary>Wörter nach „Hallo“/„Liebe“, die keine Namen sind.</summary>
    public static readonly HashSet<string> NotAGreetingName = new(StringComparer.Ordinal)
    {
        "Kollegen", "Kolleginnen", "Kollege", "Kollegin", "Alle", "Allerseits", "Team", "Zusammen", "Leute",
        "Damen", "Herren", "Kunden", "Kundinnen", "Freunde", "Mitarbeitende", "Mitarbeiter", "Nachbarn",
    };

    public static bool IsFirstName(string token)
    {
        if (FirstNames.Contains(token) || AmbiguousFirstNames.Contains(token))
            return true;
        var dash = token.IndexOf('-');
        return dash > 0 && IsFirstName(token[..dash]) && IsFirstName(token[(dash + 1)..]);
    }

    public static bool IsAmbiguous(string token) => AmbiguousFirstNames.Contains(token) && !FirstNames.Contains(token);
}
