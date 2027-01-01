using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Fortissimo.Api.Pdf;

/// <summary>
/// Die Bestandteile, die jedes Formular teilt: Briefkopf, Anschriftenfeld, Fusszeile.
/// Getrennt vom einzelnen Dokument, damit Spielauftrag und Rechnung nicht auseinanderlaufen.
///
/// QuestPDF baut unmittelbar ueber <see cref="IContainer"/> auf: Jede Methode hier schreibt
/// direkt in einen uebergebenen Container, statt eine Zwischendarstellung zurueckzugeben -
/// daher Methoden mit Seiteneffekt statt Funktionen, die einen Wert liefern.
/// </summary>
public static class Briefkopf
{
    public static readonly Color FarbeGrau = Color.FromHex("#4A5768");
    public static readonly Color FarbeGrauHell = Color.FromHex("#6E7787");

    // --- Maße nach DIN 5008, Form B -------------------------------------------------
    //
    // Damit Spielauftrag und Rechnung in einen Fensterumschlag passen, muss das
    // Anschriftfeld an einer FESTEN Stelle sitzen. Bis zum 2026-09-16 floss es hinter dem
    // Briefkopf her: Mit Logo rutschte die Anschrift nach unten, ohne Logo nach oben - im
    // Fenster stand dann irgendetwas. Deshalb sind diese Maße keine Gestaltungsfrage,
    // sondern Vorgabe, und stehen als benannte Konstanten statt als Zahlen im Ausdruck.
    //
    // Form B (die gängigere, für Briefköpfe mit Logo):
    //   Anschriftfeld      85 mm breit, 45 mm hoch
    //   Oberkante          45 mm von der Blattoberkante
    //   linker Rand        20 mm (bei Form A und B gleich)
    //   davon Zusatz- und Vermerkzone 17,7 mm - darin steht unten die Rücksendeangabe,
    //   die Anschrift selbst beginnt also bei 62,7 mm.

    /// Seitenrand links und rechts. Links ist er durch die Norm gesetzt, rechts der Symmetrie halber.
    public const float RandMm = 20f;

    /// Oberkante des Anschriftfelds, von der Blattoberkante aus.
    public const float AnschriftfeldObenMm = 45f;

    public const float AnschriftfeldBreiteMm = 85f;
    public const float AnschriftfeldHoeheMm = 45f;

    /// Zusatz- und Vermerkzone innerhalb des Anschriftfelds (5 Zeilen). Die Rücksendeangabe
    /// sitzt an ihrem UNTEREN Rand, unmittelbar über der Anschrift.
    public const float VermerkzoneHoeheMm = 17.7f;

    /// Höhe, die dem Briefkopf bleibt: Er muss genau dort enden, wo das Anschriftfeld
    /// beginnt. Wird sie geändert, verschiebt sich die Anschrift im Fenster.
    public const float BriefkopfHoeheMm = AnschriftfeldObenMm - RandMm;

    /// Eine Zeile aus Teilen, die leer sein duerfen - ohne doppelte Trennzeichen.
    public static string Zusammen(IEnumerable<string?> teile, string trenner = " · ") =>
        string.Join(trenner, teile.Select(t => t?.Trim()).Where(t => !string.IsNullOrEmpty(t)));

    /// Absenderzeile ueber dem Anschriftenfeld - so, wie es im Fensterumschlag erwartet wird:
    /// klein, einzeilig.
    public static string Absenderzeile(VereinsdatenFuerDruck verein) =>
        Zusammen([verein.Name, verein.Strasse, Zusammen([verein.Plz, verein.Ort], " ")]);

    /// <param name="abstandUnten">
    /// Abstand unter dem Briefkopf. Bei Briefen (Spielauftrag, Rechnung) steht hier 0: Dort
    /// gibt <see cref="Briefkopfbereich"/> die Höhe vor, ein zusätzlicher Abstand würde das
    /// Anschriftfeld nach unten schieben. Der Listendruck geht in keinen Umschlag und
    /// behält seinen gewohnten Abstand.
    /// </param>
    public static void Kopf(IContainer container, VereinsdatenFuerDruck verein, float abstandUnten = 26)
    {
        container.PaddingBottom(abstandUnten).Row(row =>
        {
            row.ConstantItem(130).Element(logo =>
            {
                var bytes = DatenUriZuBytes(verein.LogoDatenUri);
                // Höhe bis an den Briefkopfbereich heran: Ein quadratisches Logo wirkte in
                // einem flachen Rahmen winzig (46 pt ≈ 16 mm). FitArea behält das
                // Seitenverhältnis, breite Logos bleiben also unverändert.
                if (bytes is not null)
                    logo.MaxWidth(120).MaxHeight(BriefkopfHoeheMm, Unit.Millimetre).AlignLeft().AlignMiddle().Image(bytes).FitArea();
            });

            row.RelativeItem().Column(spalte =>
            {
                spalte.Item().AlignRight().Text(verein.Name).FontSize(9).FontColor(FarbeGrau).Medium();
                foreach (var zeile in new[] { verein.Strasse, ZusammenOderNull(verein.Plz, verein.Ort), verein.Telefon, verein.Email })
                {
                    if (!string.IsNullOrWhiteSpace(zeile))
                        spalte.Item().AlignRight().Text(zeile).FontSize(9).FontColor(FarbeGrau);
                }
            });
        });
    }

    /// Der Briefkopf eines BRIEFES - mit fester Höhe, damit das Anschriftfeld darunter
    /// immer an derselben Stelle beginnt. Für Listen gibt es <see cref="Kopf"/> ohne Rahmen.
    public static void Briefkopfbereich(IContainer container, VereinsdatenFuerDruck verein) =>
        container.Height(BriefkopfHoeheMm, Unit.Millimetre).Element(e => Kopf(e, verein, abstandUnten: 0));

    /// <summary>
    /// Das Anschriftfeld nach DIN 5008: feste Größe, zwei Zonen.
    ///
    /// Die **Rücksendeangabe** (einzeilig, klein) steht am unteren Rand der Zusatz- und
    /// Vermerkzone, also unmittelbar über der Anschrift - so verlangt es die Norm, und nur
    /// so ist sie im Umschlagfenster mit zu sehen. Sie ist kein Schmuck: Ohne sie kommt ein
    /// unzustellbarer Brief nicht zurück.
    /// </summary>
    public static void Anschriftenfeld(IContainer container, VereinsdatenFuerDruck verein, AnschriftFuerDruck empfaenger)
    {
        container
            .Width(AnschriftfeldBreiteMm, Unit.Millimetre)
            .Height(AnschriftfeldHoeheMm, Unit.Millimetre)
            .Column(spalte =>
        {
            // Zusatz- und Vermerkzone. AlignBottom setzt die Rücksendeangabe an ihr unteres
            // Ende - nicht an den Anfang, sonst stünde sie mitten im Leeren.
            spalte.Item()
                .Height(VermerkzoneHoeheMm, Unit.Millimetre)
                .AlignBottom()
                .Text(Absenderzeile(verein)).FontSize(7.5f).FontColor(FarbeGrauHell);

            spalte.Item().Text(empfaenger.Name);
            if (!string.IsNullOrWhiteSpace(empfaenger.Ansprechpartner)) spalte.Item().Text(empfaenger.Ansprechpartner);
            if (!string.IsNullOrWhiteSpace(empfaenger.Strasse)) spalte.Item().Text(empfaenger.Strasse);
            var ort = ZusammenOderNull(empfaenger.Plz, empfaenger.Ort);
            if (ort is not null) spalte.Item().Text(ort);
        });
    }

    /// Traegt, was rechtlich und praktisch auf jedes Schreiben gehoert: Vertretung,
    /// Steuernummer, Bankverbindung. Auf jeder Seite (Page.Footer wiederholt sich von
    /// selbst), damit die Angaben auch bei mehrseitigen Dokumenten nicht verlorengehen.
    ///
    /// <param name="mitFreitext">
    /// Haengt die frei formulierte Fusszeile aus den Vereinsdaten unter die Pflichtangaben.
    ///
    /// **Nur auf den beiden BRIEFEN** (Entscheidung des Nutzers vom 2026-09-20), nicht auf
    /// Listendruck und Stammblatt: Jene sind Arbeitspapiere fuer den eigenen Gebrauch, kein
    /// Schriftverkehr - ein Gruss an den Empfaenger unter einer Mitgliederliste ginge an
    /// niemanden.
    ///
    /// **Ergaenzend, nicht ersetzend**: Die drei Zeilen darueber tragen die Pflichtangaben
    /// nach Paragraf 14 UStG. Wer sie durch einen Freitext ersetzen koennte, muesste sie
    /// darin von Hand wiederholen - und die erste vergessene Steuernummer faellt erst dem
    /// Finanzamt auf.
    /// </param>
    public static void Fusszeile(IContainer container, VereinsdatenFuerDruck verein, bool mitFreitext = false)
    {
        // IsNullOrWhiteSpace statt "is null" ueberall hier: ein leerer String (statt eines
        // echten null) darf keine Zeile mit einer nackten Bezeichnung ohne Wert erzeugen
        // ("Steuernummer" ohne Nummer waere auf der Pflichtangabe schlimmer als deren Fehlen).
        var zeilen = new List<string>
        {
            Zusammen([verein.Name, string.IsNullOrWhiteSpace(verein.VertretenDurch) ? null : $"vertreten durch {verein.VertretenDurch}"]),
            Zusammen([
                verein.Webseite,
                string.IsNullOrWhiteSpace(verein.Steuernummer) ? null : $"Steuernummer {verein.Steuernummer}",
                string.IsNullOrWhiteSpace(verein.UstIdNr) ? null : $"USt-IdNr. {verein.UstIdNr}",
            ]),
            Zusammen([
                verein.BankName,
                string.IsNullOrWhiteSpace(verein.Iban) ? null : $"IBAN {verein.Iban}",
                string.IsNullOrWhiteSpace(verein.Bic) ? null : $"BIC {verein.Bic}",
            ]),
        }.Where(z => !string.IsNullOrEmpty(z)).ToList();

        // Der Freitext wird zeilenweise uebernommen, wie er eingegeben wurde: Wer im
        // Formular zwei Zeilen tippt, bekommt zwei Zeilen. Leerzeilen fallen dabei heraus -
        // sie waeren im Fuss eines Briefes nur eine Luecke, deren Herkunft niemand sieht.
        // \r\n und \n beide, weil der Text aus einem Browser kommt.
        if (mitFreitext && !string.IsNullOrWhiteSpace(verein.Druckfusszeile))
            zeilen.AddRange(verein.Druckfusszeile
                .Replace("\r\n", "\n")
                .Split('\n')
                .Select(z => z.Trim())
                .Where(z => z.Length > 0));

        container.PaddingHorizontal(40).Column(spalte =>
        {
            foreach (var zeile in zeilen)
                spalte.Item().AlignCenter().Text(zeile).FontSize(7.5f).FontColor(FarbeGrauHell);
        });
    }

    private static string? ZusammenOderNull(string? a, string? b)
    {
        var ergebnis = Zusammen([a, b], " ");
        return string.IsNullOrEmpty(ergebnis) ? null : ergebnis;
    }

    /// Zerlegt "data:image/png;base64,...." in die reinen Bilddaten - liefert null bei jedem
    /// unerwarteten Format, statt das ganze Dokument scheitern zu lassen (das Logo ist ein
    /// Nice-to-have, kein Pflichtbestandteil).
    private static byte[]? DatenUriZuBytes(string? datenUri)
    {
        if (string.IsNullOrEmpty(datenUri)) return null;
        var komma = datenUri.IndexOf(',');
        if (komma < 0) return null;
        try { return Convert.FromBase64String(datenUri[(komma + 1)..]); }
        catch (FormatException) { return null; }
    }
}
