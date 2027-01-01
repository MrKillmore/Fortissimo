namespace Fortissimo.Demodaten;

/// **Die Fiktion an einer Stelle.**
///
/// Alles, was dieses Werkzeug erzeugt, steht hier - Namen, Orte, Stuecke, Anlaesse. Der
/// Grund ist nicht Ordnung, sondern Nachpruefbarkeit: Ein Demosystem wird vorgefuehrt, oft
/// vor Fremden. Wer sicher sein will, dass darin kein einziger echter Name steckt, muss
/// genau eine Datei lesen - diese - und nicht einen Erzeuger mit dreihundert Zeilen Logik.
///
/// **Es wird nichts aus dem Bestand abgeleitet.** Kein Zugriff auf die Datenbank, keine
/// Anonymisierung echter Daten, kein Mischen. Anonymisieren heisst, Echtes so lange zu
/// verfremden, bis man es hoffentlich nicht mehr erkennt; das hier ist der andere Weg.
///
/// Der Ort heisst **Musterstadt** und der Fluss **Aue** - beides so gewaehlt, dass niemand
/// es fuer eine reale Anschrift haelt. Die Strassennamen sind gaengige Gattungsnamen, die
/// Hausnummern klein, die Postleitzahl 12345 gibt es nicht.
public static class Erfundeneswelt
{
    public const string Vereinsname = "Spielmannszug Blau-Weiß Musterstadt e.V.";
    public const string Ort = "Musterstadt";
    public const string Plz = "12345";

    /// Vierzig Vornamen, quer durch die Jahrgaenge - ein Verein hat Zehnjaehrige und
    /// Siebzigjaehrige, und die Namen unterscheiden sich entsprechend.
    public static readonly string[] VornamenWeiblich =
    [
        "Anja", "Beate", "Carolin", "Doris", "Elke", "Franziska", "Gesa", "Hanna",
        "Ida", "Jana", "Katrin", "Lena", "Merle", "Nele", "Onna", "Pia",
        "Ricarda", "Sina", "Thea", "Ulrike",
    ];

    public static readonly string[] VornamenMaennlich =
    [
        "Arne", "Bernd", "Christoph", "Dirk", "Eike", "Frank", "Gerrit", "Hauke",
        "Ingo", "Jens", "Karsten", "Lars", "Malte", "Nils", "Ole", "Peer",
        "Rüdiger", "Sven", "Timo", "Uwe",
    ];

    /// **Wer diese Liste erweitert, gleicht sie gegen den echten Bestand ab.**
    ///
    /// Nicht aus Datenschutzgruenden - hier wird nichts abgeleitet -, sondern damit eine
    /// Vorfuehrung nicht stockt: Ein Nachname, den es im echten Verein auch gibt, laesst
    /// den Zuschauer glauben, er sehe echte Daten. Beim ersten Lauf traf das auf genau
    /// einen Namen zu ("Nagel"), rein zufaellig; er ist ersetzt.
    ///
    /// Die Probe ist eine Abfrage gegen die Bestandsdatenbank:
    /// `SELECT DISTINCT lower(nachname) FROM "Mitglied" UNION SELECT lower(name) FROM "Kunde"`.
    /// Vornamen sind davon ausgenommen - "Anna" oder "Peter" kommen in jedem Verein vor,
    /// und identifizierend ist der Nachname.
    ///
    /// Nachnamen norddeutschen Zuschnitts - der Spielmannszug ist eine norddeutsche Sache,
    /// und ein Verein mit vierzig verschiedenen Sprachraeumen im Mitgliederverzeichnis
    /// saehe erfunden aus. Gattungsnamen, keine seltenen Familiennamen.
    public static readonly string[] Nachnamen =
    [
        "Ahrens", "Bruns", "Cordes", "Dettmer", "Eggers", "Frerichs", "Gerdes", "Harms",
        "Icken", "Janssen", "Kruse", "Lührs", "Meinders", "Menke", "Oltmanns", "Poppe",
        "Renken", "Siemers", "Tholen", "Ubben", "Vosgerau", "Wessels", "Zimmer",
        "Backhaus", "Claassen", "Dreyer", "Ehlers", "Focken", "Grotheer", "Hinrichs",
    ];

    public static readonly string[] Strassen =
    [
        "Am Deich", "Auedamm", "Birkenweg", "Dorfstraße", "Eichenallee", "Feldmark",
        "Gartenweg", "Hinterm Moor", "Kirchweg", "Lindenstraße", "Mühlenweg",
        "Poststraße", "Rosenweg", "Schulstraße", "Uferstraße", "Wiesengrund",
    ];

    /// Die Register eines Spielmannszugs. Sie sind keine Erfindung, sondern die Fachwelt -
    /// eine Demo mit Geige und Cello wuerde zeigen, dass niemand hingesehen hat.
    public static readonly string[] Register = ["Pfeife", "Trommel", "Fanfare", "Lyra"];

    public static readonly (string Name, string[] Stimmen)[] Instrumente =
    [
        ("Böhmflöte", ["1. Stimme", "2. Stimme", "3. Stimme"]),
        ("Piccoloflöte", ["1. Stimme", "2. Stimme"]),
        ("Marschtrommel", ["1. Stimme", "2. Stimme"]),
        ("Landsknechttrommel", ["1. Stimme"]),
        ("Becken", ["1. Stimme"]),
        ("Große Trommel", ["1. Stimme"]),
        ("Naturfanfare", ["1. Stimme", "2. Stimme"]),
        ("Lyra", ["1. Stimme"]),
    ];

    public static readonly string[] Aemter =
    [
        "Abteilungsleiter", "Stellvertretender Abteilungsleiter", "Kassenwart",
        "Schriftführer", "Jugendwart", "Ausbilder", "Notenwart", "Gerätewart",
    ];

    /// Terminarten mit Preisvorschlag in Cent. `null` heisst: kostenlos oder nicht
    /// vorbelegt - ein Verein verlangt fuer die Jahreshauptversammlung kein Honorar.
    public static readonly (string Name, int? PreisCent, bool Vortragsart)[] Terminarten =
    [
        ("Umzug", 45000, true),
        ("Platzkonzert", 35000, true),
        ("Hochzeit", 60000, true),
        ("Firmenjubiläum", 80000, true),
        ("Schützenfest", 55000, true),
        ("Laternenumzug", 25000, true),
        ("Wertungsspiel", null, true),
        ("Probenwochenende", null, false),
        ("Jahreshauptversammlung", null, false),
        ("Vereinsfest", null, false),
    ];

    /// Anlaesse fuer Termine - je Terminart eine Handvoll, damit die Liste nicht
    /// zwanzigmal "Umzug" heisst.
    /// **Je Jahr wird jeder Anlass hoechstens einmal vergeben** (siehe
    /// `Demobestand.LegeTermineAn`). Deshalb stehen hier mehrere je Terminart: Sonst hiess
    /// in der Terminliste zweimal im Januar derselbe Termin "Jahreshauptversammlung 2026",
    /// und das sieht nicht nach einem Vereinsjahr aus, sondern nach einem Fehler.
    public static readonly (string Terminart, string[] Anlaesse)[] Anlaesse =
    [
        ("Umzug", ["Schützenumzug Musterstadt", "Erntefest Auedorf", "Frühlingsumzug Neustedt",
                   "Kreisumzug Aueland", "Hafenfest Bad Auensee", "Umzug zum Deichfest"]),
        ("Platzkonzert", ["Platzkonzert Marktplatz", "Kurkonzert Bad Auensee", "Sommerkonzert im Stadtpark",
                          "Adventskonzert Kirchplatz", "Frühschoppen Vereinsheim", "Serenade im Schlosspark"]),
        ("Hochzeit", ["Hochzeit Ahrens/Bruns", "Hochzeit Kruse/Meinders", "Silberhochzeit Familie Poppe",
                      "Hochzeit Renken/Tholen", "Goldene Hochzeit Familie Eggers"]),
        ("Firmenjubiläum", ["Jubiläum Auewerke GmbH", "Richtfest Sparkasse Musterstadt",
                            "Betriebsfest Nordmolkerei", "Eröffnung Hofladen Wessels", "25 Jahre Kurverwaltung"]),
        ("Schützenfest", ["Schützenfest Musterstadt", "Schützenfest Auedorf", "Kreisschützenfest",
                          "Königsball Neustedt", "Schützenfest Aueland"]),
        ("Laternenumzug", ["Laternenumzug Grundschule", "Martinsumzug Kirchengemeinde",
                           "Laternenfest Kindergarten Aue", "Martinsumzug Auedorf"]),
        ("Wertungsspiel", ["Kreiswertungsspiel", "Landesmusikfest", "Bezirkswettbewerb Marschmusik",
                           "Pokalspiel Aueland"]),
        ("Probenwochenende", ["Probenwochenende Jugendherberge", "Registerprobenwochenende",
                              "Freizeit am Auesee", "Probentag vor dem Wertungsspiel"]),
        ("Jahreshauptversammlung", ["Jahreshauptversammlung"]),
        ("Vereinsfest", ["Sommerfest des Vereins", "Grünkohlessen", "Weihnachtsfeier",
                         "Helferfest", "Anspielen des neuen Jahres"]),
    ];

    /// Die Kunden: wer einen Spielmannszug bestellt. Vereine, Gemeinden, Firmen und
    /// Privatleute - erfundene Namen in erfundenen Orten.
    public static readonly (string Name, string? Ansprechpartner)[] Kunden =
    [
        ("Schützenverein Musterstadt von 1887", "Hauke Ahrens"),
        ("Gemeinde Auedorf", "Frau Dr. Renken"),
        ("Grundschule Am Deich", "Sekretariat"),
        ("Auewerke GmbH", "Personalabteilung"),
        ("Kirchengemeinde St. Marien", "Pastorin Wessels"),
        ("Sparkasse Musterstadt", "Vorstandsbüro"),
        ("Kurverwaltung Bad Auensee", "Veranstaltungsbüro"),
        ("Nordmolkerei eG", "Herr Oltmanns"),
        ("Kindergarten Aue", "Leitung"),
        ("Stadt Neustedt", "Ordnungsamt"),
        ("Familie Kruse", null),
        ("Familie Poppe", null),
    ];

    /// Maersche und Konzertstuecke. **Alle Titel sind erfunden**; gaengige Maersche sind
    /// zwar gemeinfrei, aber ein erfundener Verein spielt erfundene Stuecke, und niemand
    /// soll aus dem Notenarchiv der Demo auf ein echtes Archiv schliessen.
    public static readonly (string Titel, string Komponist, string Gattung, bool Konzert, int Grad)[] Musikstuecke =
    [
        ("Gruß an Musterstadt", "H. Focken", "Marsch", false, 2),
        ("Auelandmarsch", "H. Focken", "Marsch", false, 2),
        ("Deichgrafen-Parade", "W. Siemers", "Marsch", false, 3),
        ("Blau-Weiß voran", "W. Siemers", "Marsch", false, 1),
        ("Alte Mühle", "J. Tholen", "Marsch", false, 2),
        ("Nordlichter", "J. Tholen", "Marsch", false, 3),
        ("Fanfare zum Fest", "B. Icken", "Fanfare", false, 2),
        ("Sturmflut-Signal", "B. Icken", "Fanfare", false, 4),
        ("Abendlied am Deich", "M. Dreyer", "Choral", true, 3),
        ("Choral der Auedörfer", "M. Dreyer", "Choral", true, 2),
        ("Suite Musterstadt, 1. Satz", "K. Grotheer", "Konzertstück", true, 4),
        ("Suite Musterstadt, 2. Satz", "K. Grotheer", "Konzertstück", true, 5),
        ("Suite Musterstadt, 3. Satz", "K. Grotheer", "Konzertstück", true, 5),
        ("Spielmannsweise", "unbekannt", "Marsch", false, 1),
        ("Kleiner Zapfenstreich", "traditionell", "Marsch", false, 3),
        ("Jugendfanfare", "L. Hinrichs", "Fanfare", false, 1),
        ("Erntedank", "L. Hinrichs", "Choral", true, 2),
        ("Marsch der Pfeifer", "G. Backhaus", "Marsch", false, 3),
        ("Trommelwirbel-Etüde", "G. Backhaus", "Konzertstück", true, 4),
        ("Festmusik zum Jubiläum", "C. Claassen", "Konzertstück", true, 4),
    ];

    /// Die Ausruestung eines Zugs: Instrumente des Vereins und Uniformteile.
    public static readonly (string Typ, string Auspraegung)[] Ausruestung =
    [
        ("Instrument", "Böhmflöte, Zugführermodell"),
        ("Instrument", "Marschtrommel, groß"),
        ("Instrument", "Große Trommel mit Tragegestell"),
        ("Instrument", "Becken, Paar"),
        ("Instrument", "Naturfanfare in B"),
        ("Instrument", "Lyra, 25 Töne"),
        ("Uniformjacke", "Blau mit weißer Paspel"),
        ("Regenjacke", "Blau, wasserdicht"),
        ("Tragegestell", "Marschtrommel"),
        ("Notenständer", "Marschgabel"),
        ("Notenhalter", "Am Instrument"),
    ];

    /// Die Mailtexte der Vereinsdaten - damit Spielauftrag und Rechnung in der Demo
    /// vorzeigbar sind und nicht leer bleiben.
    public const string MailtextSpielauftrag =
        """
        Sehr geehrte Damen und Herren,

        anbei erhalten Sie den Spielauftrag für {termin} am {datum}.
        Bitte senden Sie uns ein unterschriebenes Exemplar zurück.

        Mit freundlichen Grüßen
        {verein}
        """;

    public const string MailtextRechnung =
        """
        Sehr geehrte Damen und Herren,

        anbei erhalten Sie unsere Rechnung {rechnungsnummer} für {termin} am {datum}.

        Mit freundlichen Grüßen
        {verein}
        """;
}
