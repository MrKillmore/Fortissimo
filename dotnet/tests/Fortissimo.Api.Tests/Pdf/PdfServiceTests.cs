using Fortissimo.Api.Pdf;
using UglyToad.PdfPig;

namespace Fortissimo.Api.Tests.Pdf;

/// Portiert backend/src/pdf/pdf.service.spec.ts, erweitert um Textextraktion (PdfPig): ein
/// PDF ist Bytes - hier wird bewiesen, dass es (a) tatsaechlich eines ist (Magic Bytes,
/// nicht-triviale Laenge) und (b) die berechneten Betraege lesbar enthaelt, nicht nur
/// irgendeinen Text.
public class PdfServiceTests
{
    private readonly PdfService service = new();

    [OneTimeSetUp]
    public void EinmaligVorher() => PdfSchriften.Registrieren();

    private static readonly AnschriftFuerDruck Kunde = new("Test-Kunde GmbH", "Frau Muster", "Musterstr. 1", "12345", "Musterstadt");

    private static readonly VereinsdatenFuerDruck Verein = new(
        "Spielmannszug Musterstadt", "Hauptstraße 1", "12345", "Musterstadt", "0123 123456", "vorstand@musterstadt.example",
        "musterstadt.example", "75/123/45678", null, false, "Sparkasse Musterstadt", "DE02120300000000202051",
        "SBREDE22XXX", "Hans Schmidt", null, null);

    private static readonly Drucktexte LeereTexte = new(null, null);

    private static string ExtrahiereText(byte[] pdf)
    {
        using var doc = PdfDocument.Open(pdf);
        return string.Join(" ", doc.GetPages().Select(p => p.Text));
    }

    private static void IstGueltigesPdf(byte[] pdf, int mindestlaenge = 500)
    {
        Assert.That(pdf.Length, Is.GreaterThan(mindestlaenge));
        Assert.That(System.Text.Encoding.ASCII.GetString(pdf, 0, 4), Is.EqualTo("%PDF"));
    }

    [Test]
    public void RenderSpielauftrag_erzeugt_ein_gueltiges_Pdf_mit_allen_optionalen_Feldern()
    {
        var pdf = service.RenderSpielauftrag(new SpielauftragPdfData(
            Verein, LeereTexte,
            new SpielauftragTerminDaten("Hochzeit Schmidt", new DateTime(2027, 6, 1), "Rathaus Musterstadt", "14:00", "Vereinsheim", "12:30", 180, 45, 50000),
            Kunde));

        IstGueltigesPdf(pdf);
        var text = ExtrahiereText(pdf);
        Assert.That(text, Does.Contain("Spielauftrag"));
        Assert.That(text, Does.Contain("Hochzeit Schmidt"));
        Assert.That(text, Does.Contain("Rathaus Musterstadt"));
        Assert.That(text, Does.Contain("500,00"));
    }

    [Test]
    public void RenderSpielauftrag_ohne_optionale_Termin_Felder_ist_kostenlos_und_gueltig()
    {
        var pdf = service.RenderSpielauftrag(new SpielauftragPdfData(
            Verein, LeereTexte,
            new SpielauftragTerminDaten("Wettbewerb", new DateTime(2027, 6, 1), null, null, null, null, null, null, null),
            new AnschriftFuerDruck("Minimal-Kunde", null, null, null, null)));

        IstGueltigesPdf(pdf);
        Assert.That(ExtrahiereText(pdf), Does.Contain("kostenlos"));
    }

    [Test]
    public void RenderSpielauftrag_behandelt_0_als_gesetzten_nicht_leeren_Wert()
    {
        var pdf = service.RenderSpielauftrag(new SpielauftragPdfData(
            Verein, LeereTexte,
            new SpielauftragTerminDaten("Benefizkonzert", new DateTime(2027, 6, 1), null, null, null, null, 0, 0, 0),
            new AnschriftFuerDruck("Benefiz-Kunde", null, null, null, null)));

        IstGueltigesPdf(pdf);
        var text = ExtrahiereText(pdf);
        // 0 EUR ist NICHT "kostenlos" - der Preis wurde explizit auf 0 gesetzt, nicht weggelassen.
        Assert.That(text, Does.Not.Contain("kostenlos"));
        Assert.That(text, Does.Contain("0,00"));
        Assert.That(text, Does.Contain("0 Minuten"));
    }

    [Test]
    public void RenderSpielauftrag_nimmt_die_frei_formulierbaren_Texte_auf()
    {
        var pdf = service.RenderSpielauftrag(new SpielauftragPdfData(
            Verein, new Drucktexte("hiermit bestätigen wir folgenden Auftritt:", "Bitte um Strom."),
            new SpielauftragTerminDaten("Stadtfest", new DateTime(2027, 5, 20), null, null, null, null, null, null, 50000),
            Kunde));

        var text = ExtrahiereText(pdf);
        Assert.That(text, Does.Contain("hiermit bestätigen wir folgenden Auftritt"));
        Assert.That(text, Does.Contain("Bitte um Strom"));
    }

    [Test]
    public void RenderRechnung_weist_Netto_Steuer_und_Gesamtbetrag_getrennt_aus()
    {
        // 500,00 EUR brutto bei 7 %: Steuer 32,71 EUR (steuerAusBrutto(50000, 7), siehe
        // SteuerTests) - hier als fixes Literal, nicht ueber Steuer.AusBrutto aufgerufen.
        var pdf = service.RenderRechnung(new RechnungPdfData(
            Verein, LeereTexte, "1234001", new DateTime(2027, 6, 5),
            new RechnungTerminDaten("Hochzeit Schmidt", new DateTime(2027, 6, 1)),
            Kunde, 50000, 7, 3271));

        IstGueltigesPdf(pdf);
        var text = ExtrahiereText(pdf);
        Assert.That(text, Does.Contain("Rechnungsnummer 1234001"));
        Assert.That(text, Does.Contain("467,29")); // Netto
        Assert.That(text, Does.Contain("32,71"));  // Steuer
        Assert.That(text, Does.Contain("500,00")); // Brutto/Gesamt
        Assert.That(text, Does.Contain("Umsatzsteuer 7"));
    }

    [Test]
    public void RenderRechnung_druckt_das_Ausstellungsdatum_in_Europe_Berlin_nicht_in_UTC()
    {
        // Rechnung.CreatedAt ist ein echter UTC-Zeitstempel (siehe RechnungenRepository.Create:
        // DateTime.UtcNow). 30.06.2026 23:30 UTC liegt in Berlin (CEST, UTC+2 im Sommer)
        // bereits am 01.07.2026 01:30 - ohne Umrechnung stuende der falsche Tag auf der
        // Rechnung (§ 14 Abs. 4 Nr. 3 UStG: das Ausstellungsdatum ist Pflichtangabe).
        var erstelltUtc = new DateTime(2026, 6, 30, 23, 30, 0, DateTimeKind.Utc);
        var pdf = service.RenderRechnung(new RechnungPdfData(
            Verein, LeereTexte, "1234099", erstelltUtc,
            new RechnungTerminDaten("Sommerfest", new DateTime(2026, 6, 1)),
            Kunde, 10000, 7, 654));

        var text = ExtrahiereText(pdf);
        Assert.That(text, Does.Contain("01.07.2026"));
        Assert.That(text, Does.Not.Contain("30.06.2026"));
    }

    [Test]
    public void RenderRechnung_ohne_Umsatzsteuer_beim_Kleinunternehmer()
    {
        var pdf = service.RenderRechnung(new RechnungPdfData(
            Verein with { Kleinunternehmer = true }, LeereTexte, "1234007", new DateTime(2026, 8, 28),
            new RechnungTerminDaten("Stadtfest", new DateTime(2027, 5, 20)),
            Kunde, 50000, 0, 0));

        IstGueltigesPdf(pdf);
        var text = ExtrahiereText(pdf);
        Assert.That(text, Does.Contain("§ 19 UStG"));
        Assert.That(text, Does.Contain("500,00"));
        // Kein ausgewiesener Steuersatz - nur der Hinweis nach § 19 UStG erwaehnt das Wort.
        Assert.That(text, Does.Not.Contain("Umsatzsteuer 0"));
        Assert.That(text, Does.Not.Contain("Netto-Betrag"));
    }

    [Test]
    public void RenderRechnung_kommt_mit_einem_Verein_ohne_gepflegte_Angaben_zurecht()
    {
        var leererVerein = new VereinsdatenFuerDruck("Fortissimo", null, null, null, null, null, null, null, null, false, null, null, null, null, null, null);
        var pdf = service.RenderRechnung(new RechnungPdfData(
            leererVerein, LeereTexte, "1234001", new DateTime(2026, 8, 28), new RechnungTerminDaten("Probe", new DateTime(2026, 9, 1)),
            Kunde, 10000, 19, 1597));

        IstGueltigesPdf(pdf, mindestlaenge: 0);
    }

    [Test]
    public void RenderListe_erzeugt_ein_gueltiges_Pdf_mit_Titel_Spalten_und_Zeilen()
    {
        var pdf = service.RenderListe(new ListePdfData(
            Verein, "Mitglieder", ["Nachname", "Vorname", "Nummer"],
            [["Abel", "Wilfried", "0005000"], ["Alfke", "Dieter", "000400"]],
            new DateTime(2026, 8, 29, 10, 0, 0)));

        Assert.That(pdf.Length, Is.GreaterThan(0));
        Assert.That(System.Text.Encoding.ASCII.GetString(pdf, 0, 5), Is.EqualTo("%PDF-"));
        var text = ExtrahiereText(pdf);
        Assert.That(text, Does.Contain("Mitglieder"));
        Assert.That(text, Does.Contain("Abel"));
        Assert.That(text, Does.Contain("2 Einträge"));
    }

    [Test]
    public void RenderListe_scheitert_nicht_an_einem_Zeichen_das_Roboto_nicht_hat()
    {
        // POST /pdf/liste druckt beliebigen Text aus dem Frontend (Terminbezeichnungen,
        // Anlaesse, ...). Ein Emoji ist in Roboto (einer reinen Text-Schriftart) garantiert
        // nicht enthalten - QuestPDFs Settings.CheckIfAllTextGlyphsAreAvailable muss dafuer
        // auf false stehen (siehe PdfSchriften.Registrieren), sonst wirft das Rendern statt
        // nur eine Ersatzbox zu zeichnen (wie pdfmake es an der Stelle tut).
        var pdf = service.RenderListe(new ListePdfData(
            Verein, "Liste mit Emoji 😀", ["Anlass"], [["Stadtfest 🎉"]], new DateTime(2026, 8, 29)));

        IstGueltigesPdf(pdf, mindestlaenge: 0);
    }

    [Test]
    public void RenderListe_liegt_bei_mehr_als_fuenf_Spalten_quer()
    {
        var spalten = Enumerable.Range(1, 6).Select(i => $"Spalte{i}").ToList();
        var pdf = service.RenderListe(new ListePdfData(Verein, "Breite Liste", spalten, [Enumerable.Range(1, 6).Select(i => $"Wert{i}").ToList()], new DateTime(2026, 8, 29)));

        // A4 quer: Breite (842pt) > Hoehe (595pt) - die erste Seite eines PDF/A4-Dokuments
        // traegt MediaBox [0 0 842 595] statt [0 0 595 842].
        using var doc = PdfDocument.Open(pdf);
        var seite = doc.GetPage(1);
        Assert.That(seite.Width, Is.GreaterThan(seite.Height));
    }

    [Test]
    public void RenderListe_liegt_bei_bis_zu_fuenf_Spalten_hochkant()
    {
        var pdf = service.RenderListe(new ListePdfData(Verein, "Schmale Liste", ["A", "B"], [["1", "2"]], new DateTime(2026, 8, 29)));

        using var doc = PdfDocument.Open(pdf);
        var seite = doc.GetPage(1);
        Assert.That(seite.Height, Is.GreaterThan(seite.Width));
    }

    // --- Anschriftfeld nach DIN 5008 (2026-09-16) -----------------------------------
    //
    // Bis dahin floss das Anschriftfeld hinter dem Briefkopf her: Mit Logo rutschte die
    // Anschrift nach unten, ohne Logo nach oben - im Fensterumschlag stand dann
    // irgendetwas. Diese Prüfungen messen die tatsächliche Lage im PDF nach, statt nur
    // festzustellen, dass der Name irgendwo vorkommt.

    /// Ein 1×1-Pixel-PNG als Daten-URI. Es geht hier nicht ums Aussehen, sondern darum,
    /// dass ÜBERHAUPT ein Logo da ist - genau das hat die Anschrift bisher verschoben.
    private const string EinPixelLogo =
        "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    private static VereinsdatenFuerDruck VereinMitLogo(string? logo) => new(
        "Spielmannszug Musterstadt", "Hauptstraße 1", "12345", "Musterstadt", "0123 123456", "vorstand@musterstadt.example",
        "musterstadt.example", "75/123/45678", null, false, "Sparkasse Musterstadt", "DE02120300000000202051",
        "SBREDE22XXX", "Hans Schmidt", null, logo);

    /// Millimeter von der OBEREN Blattkante bis zur Oberkante des gesuchten Wortes.
    /// PdfPig zählt von unten links, DIN 5008 von oben - deshalb die Umrechnung hier an
    /// einer Stelle statt in jeder Prüfung.
    /// <param name="hoechstensPunkt">
    /// Obergrenze der Schriftgröße. Nötig, weil der Vereinsname ZWEIMAL auf dem Blatt
    /// steht: im Briefkopf (9 pt) und in der Rücksendeangabe (7,5 pt). Ohne diese
    /// Unterscheidung fände die Suche den Briefkopf und die Prüfung wäre wertlos - genau
    /// das ist beim ersten Lauf passiert.
    /// </param>
    private static double MmVonOben(byte[] pdf, string wortanfang, double hoechstensPunkt = 99)
    {
        using var doc = PdfDocument.Open(pdf);
        var seite = doc.GetPages().First();
        var wort = seite.GetWords()
            .Where(w => w.Text.StartsWith(wortanfang, StringComparison.Ordinal))
            .First(w => w.Letters[0].PointSize <= hoechstensPunkt);
        return (seite.Height - wort.BoundingBox.Top) / 72.0 * 25.4;
    }

    private static double MmVonLinks(byte[] pdf, string wortanfang)
    {
        using var doc = PdfDocument.Open(pdf);
        var wort = doc.GetPages().First().GetWords().First(w => w.Text.StartsWith(wortanfang, StringComparison.Ordinal));
        return wort.BoundingBox.Left / 72.0 * 25.4;
    }

    private byte[] Spielauftrag(string? logo) => service.RenderSpielauftrag(new SpielauftragPdfData(
        VereinMitLogo(logo), LeereTexte,
        new SpielauftragTerminDaten("Hochzeit Schmidt", new DateTime(2027, 6, 1), null, null, null, null, null, null, 50000),
        Kunde));

    /// **Der Kern des Befundes.** Ob ein Logo im Briefkopf steht oder nicht, darf die
    /// Anschrift nicht um einen Millimeter verschieben.
    ///
    /// SABOTAGE: In `Briefkopf.Briefkopfbereich` das `.Height(...)` entfernen - dann
    /// unterscheiden sich die beiden Werte und diese Prüfung wird rot.
    [Test]
    public void Das_Logo_verschiebt_die_Anschrift_nicht()
    {
        var mitLogo = MmVonOben(Spielauftrag(EinPixelLogo), "Test-Kunde");
        var ohneLogo = MmVonOben(Spielauftrag(null), "Test-Kunde");

        Assert.That(mitLogo, Is.EqualTo(ohneLogo).Within(0.5),
            $"mit Logo {mitLogo:F1} mm, ohne {ohneLogo:F1} mm - im Fensterumschlag wäre das sichtbar");
    }

    /// Die Anschrift beginnt in der Anschriftzone: 45 mm Feldoberkante + 17,7 mm
    /// Vermerkzone = 62,7 mm. Die Toleranz deckt die Zeilenhöhe ab, nicht mehr.
    [Test]
    public void Die_Anschrift_beginnt_in_der_Anschriftzone()
    {
        var oben = MmVonOben(Spielauftrag(EinPixelLogo), "Test-Kunde");

        var soll = Briefkopf.AnschriftfeldObenMm + Briefkopf.VermerkzoneHoeheMm;
        Assert.That(oben, Is.EqualTo(soll).Within(4),
            $"Anschrift bei {oben:F1} mm, erwartet rund {soll:F1} mm (DIN 5008 Form B)");
    }

    /// Die Rücksendeangabe gehört an den unteren Rand der Vermerkzone - unmittelbar über
    /// der Anschrift und damit im Umschlagfenster sichtbar. Ohne sie kommt ein
    /// unzustellbarer Brief nicht zurück.
    [Test]
    public void Die_Absenderzeile_steht_direkt_ueber_der_Anschrift()
    {
        var pdf = Spielauftrag(EinPixelLogo);
        // 8 pt als Grenze: die Rücksendeangabe ist 7,5 pt, der Briefkopf 9 pt.
        var absender = MmVonOben(pdf, "Spielmannszug", hoechstensPunkt: 8);
        var anschrift = MmVonOben(pdf, "Test-Kunde");

        Assert.Multiple(() =>
        {
            Assert.That(absender, Is.LessThan(anschrift), "die Rücksendeangabe steht ÜBER der Anschrift");
            Assert.That(anschrift - absender, Is.LessThan(8),
                "und unmittelbar darüber, nicht irgendwo in der Vermerkzone");
            Assert.That(absender, Is.GreaterThan(Briefkopf.AnschriftfeldObenMm - 2),
                "aber nicht oberhalb des Anschriftfelds - dort wäre sie im Fenster nicht zu sehen");
        });
    }

    /// Linker Rand nach Norm: 20 mm, für Briefkopf wie Anschrift.
    [Test]
    public void Das_Anschriftfeld_haelt_den_linken_Rand_der_Norm()
    {
        Assert.That(MmVonLinks(Spielauftrag(EinPixelLogo), "Test-Kunde"),
            Is.EqualTo(Briefkopf.RandMm).Within(1));
    }

    /// Dieselben Maße gelten für die Rechnung - sie geht in denselben Umschlag.
    [Test]
    public void Die_Rechnung_haelt_dieselben_Masse()
    {
        var pdf = service.RenderRechnung(new RechnungPdfData(
            VereinMitLogo(EinPixelLogo), LeereTexte, "1234001", new DateTime(2027, 6, 5),
            new RechnungTerminDaten("Hochzeit Schmidt", new DateTime(2027, 6, 1)),
            Kunde, 50000, 7, 3271));

        Assert.That(MmVonOben(pdf, "Test-Kunde"),
            Is.EqualTo(Briefkopf.AnschriftfeldObenMm + Briefkopf.VermerkzoneHoeheMm).Within(4));
    }


    // -- Die eigene Fusszeile aus den Vereinsdaten (Nutzer am 2026-09-20) --------------
    //
    // Sie steht UNTER den Pflichtangaben und NUR auf den beiden Briefen. Beide Haelften
    // brauchen eine Zusicherung: Ohne die zweite (Liste) bliebe gruen, was sie stumpf
    // ueberall druckt, und ohne die Pflichtangaben-Zusicherung bliebe gruen, was sie
    // ersetzt statt ergaenzt.

    private static readonly VereinsdatenFuerDruck VereinMitFusszeile = Verein with
    {
        Druckfusszeile = "Wir spielen seit 1925.\nMitglied im Kreismusikverband.",
    };

    [Test]
    public void Die_eigene_Fusszeile_steht_auf_der_Rechnung()
    {
        var pdf = service.RenderRechnung(new RechnungPdfData(
            VereinMitFusszeile, LeereTexte, "1234001", new DateTime(2026, 8, 28),
            new RechnungTerminDaten("Stadtfest", new DateTime(2026, 9, 1)), Kunde, 10000, 7, 654));

        var text = ExtrahiereText(pdf);
        Assert.Multiple(() =>
        {
            // Beide Zeilen - der Text ist mehrzeilig, und jede Zeile wird eine eigene.
            Assert.That(text, Does.Contain("Wir spielen seit 1925."));
            Assert.That(text, Does.Contain("Mitglied im Kreismusikverband."));
            // ERGAENZEND, nicht ersetzend: Die Pflichtangaben nach Paragraf 14 UStG stehen
            // weiterhin da. Genau das war die Entscheidung des Nutzers.
            Assert.That(text, Does.Contain("75/123/45678"), "Steuernummer");
            Assert.That(text, Does.Contain("DE02120300000000202051"), "IBAN");
            Assert.That(text, Does.Contain("Hans Schmidt"), "Vertretung");
        });
    }

    [Test]
    public void Die_eigene_Fusszeile_steht_auch_auf_dem_Spielauftrag()
    {
        var pdf = service.RenderSpielauftrag(new SpielauftragPdfData(
            VereinMitFusszeile, LeereTexte,
            new SpielauftragTerminDaten("Stadtfest", new DateTime(2027, 6, 1), null, null, null, null, null, null, 50000),
            Kunde));

        Assert.That(ExtrahiereText(pdf), Does.Contain("Wir spielen seit 1925."));
    }

    /// **Nicht** auf dem Listendruck: Eine Mitgliederliste ist ein Arbeitspapier fuer den
    /// eigenen Gebrauch, kein Schriftverkehr - ein Gruss an den Empfaenger ginge dort an
    /// niemanden (Entscheidung des Nutzers vom 2026-09-20).
    [Test]
    public void Die_eigene_Fusszeile_steht_NICHT_auf_dem_Listendruck()
    {
        var pdf = service.RenderListe(new ListePdfData(
            VereinMitFusszeile, "Mitglieder", ["Nachname"], [["Abel"]], new DateTime(2026, 8, 29)));

        var text = ExtrahiereText(pdf);
        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Not.Contain("Wir spielen seit 1925."));
            // Die Pflichtangaben bleiben aber auch hier stehen - abgeschaltet ist nur der
            // Freitext, nicht die ganze Fusszeile.
            Assert.That(text, Does.Contain("75/123/45678"));
        });
    }

    /// Eine Fusszeile aus lauter Leerraum darf keine leeren Zeilen in den Fuss setzen - das
    /// waere eine Luecke, deren Herkunft niemand sieht.
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("\n\n")]
    public void Eine_leere_Fusszeile_aendert_nichts(string fusszeile)
    {
        var ohne = service.RenderRechnung(RechnungMit(Verein));
        var mit = service.RenderRechnung(RechnungMit(Verein with { Druckfusszeile = fusszeile }));

        Assert.That(ExtrahiereText(mit), Is.EqualTo(ExtrahiereText(ohne)));
    }

    private static RechnungPdfData RechnungMit(VereinsdatenFuerDruck verein) => new(
        verein, LeereTexte, "1234001", new DateTime(2026, 8, 28),
        new RechnungTerminDaten("Stadtfest", new DateTime(2026, 9, 1)), Kunde, 10000, 7, 654);

    /// <summary>The documents are set in the embedded Roboto, not in a font of the host.</summary>
    [Test]
    public void Die_Dokumente_sind_in_Roboto_gesetzt()
    {
        var pdf = service.RenderSpielauftrag(new SpielauftragPdfData(
            Verein, LeereTexte,
            new SpielauftragTerminDaten("Umzug", new DateTime(2027, 6, 1), "Rathaus", "14:00", "Heim", "12:30", 180, 45, 100),
            Kunde));

        using var doc = PdfDocument.Open(pdf);
        var schriften = doc.GetPages().SelectMany(p => p.Letters)
            .Select(l => l.FontName![(l.FontName!.IndexOf('+') + 1)..]).Distinct().ToList();

        Assert.That(schriften, Is.EquivalentTo(new[] { "Roboto-Regular", "Roboto-Medium" }));
    }
}
