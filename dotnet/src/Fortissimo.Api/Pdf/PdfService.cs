using System.Globalization;
using Fortissimo.Api.Common;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Fortissimo.Api.Pdf;

/// <summary>
/// Erzeugt die drei Vorlagen des Vereins mit QuestPDF. Reiner Renderer: liest selbst keine
/// Daten, bekommt alles fertig hereingereicht.
///
/// Alle drei Methoden sind bewusst synchron (kein <c>Task</c>): QuestPDFs Renderaufruf ist
/// reine CPU-Arbeit ohne I/O, ein <c>Task.FromResult</c>-Wrapper haette hier keinen Nutzen.
/// </summary>
public sealed class PdfService
{
    private const float FontGross = 10.5f;

    public byte[] RenderSpielauftrag(SpielauftragPdfData data)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                // Nach DIN 5008: 20 mm links (Vorgabe der Norm), rechts symmetrisch, oben
                // ebenfalls 20 mm - zusammen mit der festen Briefkopfhöhe ergibt das die
                // geforderten 45 mm bis zur Oberkante des Anschriftfelds.
                page.MarginLeft(Briefkopf.RandMm, Unit.Millimetre);
                page.MarginTop(Briefkopf.RandMm, Unit.Millimetre);
                page.MarginRight(Briefkopf.RandMm, Unit.Millimetre);
                page.MarginBottom(72);
                page.DefaultTextStyle(x => x.FontFamily(PdfSchriften.Familie).FontSize(FontGross).LineHeight(1.25f));
                page.Footer().Element(f => Briefkopf.Fusszeile(f, data.Verein, mitFreitext: true));

                page.Content().Column(spalte =>
                {
                    spalte.Item().Element(e => Briefkopf.Briefkopfbereich(e, data.Verein));
                    spalte.Item().Element(e => Briefkopf.Anschriftenfeld(e, data.Verein, data.Kunde));

                    spalte.Item().Text("Spielauftrag").FontSize(17).Medium();
                    spalte.Item().PaddingBottom(14).Text($"{data.Termin.Bezeichnung} am {FormatDatum(data.Termin.Datum)}").FontSize(11).Medium();

                    if (!string.IsNullOrEmpty(data.Texte.Einleitung))
                        spalte.Item().PaddingBottom(14).Text(data.Texte.Einleitung);

                    spalte.Item().PaddingBottom(16).Table(table =>
                    {
                        table.ColumnsDefinition(columns => { columns.ConstantColumn(110); columns.RelativeColumn(); });

                        void Zeile(string label, string wert, bool fett = false)
                        {
                            table.Cell().Element(TabellenZelle).Text(t => { var s = t.Span(label); if (fett) s.Medium(); });
                            table.Cell().Element(TabellenZelle).Text(t => { var s = t.Span(wert); if (fett) s.Medium(); });
                        }

                        var t = data.Termin;
                        Zeile("Termin", t.Bezeichnung);
                        Zeile("Datum", FormatDatum(t.Datum));
                        if (!string.IsNullOrWhiteSpace(t.Auftrittsort))
                            Zeile("Auftrittsort", Briefkopf.Zusammen([t.Auftrittsort, UhrzeitZusatz(t.AuftrittsortUhrzeit)], ", "));
                        if (!string.IsNullOrWhiteSpace(t.Treffpunkt))
                            Zeile("Treffpunkt", Briefkopf.Zusammen([t.Treffpunkt, UhrzeitZusatz(t.TreffpunktUhrzeit)], ", "));
                        if (t.DauerGesamtMinuten is not null) Zeile("Dauer gesamt", $"{t.DauerGesamtMinuten} Minuten");
                        if (t.DauerAuftrittMinuten is not null) Zeile("Dauer Auftritt", $"{t.DauerAuftrittMinuten} Minuten");
                        Zeile("Vereinbarter Preis", t.PreisCent is not null ? FormatEuro(t.PreisCent.Value) : "kostenlos", fett: true);
                    });

                    if (!string.IsNullOrEmpty(data.Texte.Schluss))
                        spalte.Item().PaddingBottom(8).Text(data.Texte.Schluss);

                    spalte.Item().PaddingTop(34).Row(row =>
                    {
                        row.RelativeItem().Element(e => Unterschriftenfeld(e, "Ort, Datum, Unterschrift Auftraggeber"));
                        row.RelativeItem().PaddingLeft(24).Element(e => Unterschriftenfeld(e, $"Ort, Datum, Unterschrift {data.Verein.Name}"));
                    });
                });
            });
        }).GeneratePdf();
    }

    public byte[] RenderRechnung(RechnungPdfData data)
    {
        // Der vereinbarte Preis ist der Endpreis. Ausgewiesen wird trotzdem beides, denn
        // § 14 Abs. 4 UStG verlangt das Entgelt und den Steuerbetrag getrennt.
        var nettoCent = data.BruttoCent - data.SteuerbetragCent;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                // Nach DIN 5008: 20 mm links (Vorgabe der Norm), rechts symmetrisch, oben
                // ebenfalls 20 mm - zusammen mit der festen Briefkopfhöhe ergibt das die
                // geforderten 45 mm bis zur Oberkante des Anschriftfelds.
                page.MarginLeft(Briefkopf.RandMm, Unit.Millimetre);
                page.MarginTop(Briefkopf.RandMm, Unit.Millimetre);
                page.MarginRight(Briefkopf.RandMm, Unit.Millimetre);
                page.MarginBottom(72);
                page.DefaultTextStyle(x => x.FontFamily(PdfSchriften.Familie).FontSize(FontGross).LineHeight(1.25f));
                page.Footer().Element(f => Briefkopf.Fusszeile(f, data.Verein, mitFreitext: true));

                page.Content().Column(spalte =>
                {
                    spalte.Item().Element(e => Briefkopf.Briefkopfbereich(e, data.Verein));
                    spalte.Item().Element(e => Briefkopf.Anschriftenfeld(e, data.Verein, data.Kunde));

                    spalte.Item().PaddingBottom(4).Row(row =>
                    {
                        row.RelativeItem().Text("Rechnung").FontSize(17).Medium();
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().AlignRight().Text($"Rechnungsnummer {data.Rechnungsnummer}").FontSize(9.5f);
                            c.Item().AlignRight().Text(FormatAusstellungsdatum(data.Rechnungsdatum)).FontSize(9.5f);
                        });
                    });
                    spalte.Item().PaddingBottom(14).Text($"{data.Termin.Bezeichnung} am {FormatDatum(data.Termin.Datum)}").FontSize(11).Medium();

                    if (!string.IsNullOrEmpty(data.Texte.Einleitung))
                        spalte.Item().PaddingBottom(14).Text(data.Texte.Einleitung);

                    spalte.Item().PaddingBottom(12).Table(table =>
                    {
                        table.ColumnsDefinition(columns => { columns.RelativeColumn(); columns.ConstantColumn(110); });

                        void Zeile(string label, string betrag, bool fett = false)
                        {
                            table.Cell().Element(TabellenZelle).Text(t => { var s = t.Span(label); if (fett) s.Medium(); });
                            table.Cell().Element(TabellenZelle).AlignRight().Text(t => { var s = t.Span(betrag); if (fett) s.Medium(); });
                        }

                        if (data.Verein.Kleinunternehmer)
                        {
                            Zeile("Betrag", FormatEuro(data.BruttoCent), fett: true);
                        }
                        else
                        {
                            Zeile("Netto-Betrag", FormatEuro(nettoCent));
                            Zeile($"Umsatzsteuer {data.SteuersatzProzent} %", FormatEuro(data.SteuerbetragCent));
                            Zeile("Gesamtbetrag", FormatEuro(data.BruttoCent), fett: true);
                        }
                    });

                    // Ohne diesen Hinweis waere eine Rechnung ohne ausgewiesene Steuer nicht
                    // nachvollziehbar - und nach § 14 Abs. 4 UStG unvollstaendig.
                    if (data.Verein.Kleinunternehmer)
                        spalte.Item().PaddingBottom(12).Text("Gemäß § 19 UStG wird keine Umsatzsteuer berechnet.").FontSize(9.5f);

                    if (!string.IsNullOrEmpty(data.Texte.Schluss))
                        spalte.Item().Text(data.Texte.Schluss);
                });
            });
        }).GeneratePdf();
    }

    /// <summary>
    /// Druckt eine Liste so, wie sie am Bildschirm steht (gefiltert und sortiert) - Titel,
    /// Spaltenkoepfe und Zeilen kommen fertig vom Aufrufer, der Erzeuger liest selbst keine
    /// Daten. Breite Listen liegen quer, damit die Spalten nicht zerquetscht werden; wird es
    /// auch quer zu eng, schrumpft stufenweise die Schrift.
    /// </summary>
    public byte[] RenderListe(ListePdfData data)
    {
        var spaltenZahl = data.Spalten.Count;
        var quer = spaltenZahl > 5;
        var schrift = spaltenZahl > 12 ? 6.5f : spaltenZahl > 9 ? 7.5f : 8.5f;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(quer ? PageSizes.A4.Landscape() : PageSizes.A4);
                page.MarginLeft(40); page.MarginTop(40); page.MarginRight(40); page.MarginBottom(56);
                page.DefaultTextStyle(x => x.FontFamily(PdfSchriften.Familie).FontSize(schrift).LineHeight(1.15f));
                page.Footer().Element(f => Briefkopf.Fusszeile(f, data.Verein));

                page.Content().Column(spalte =>
                {
                    spalte.Item().Element(e => Briefkopf.Kopf(e, data.Verein));

                    spalte.Item().PaddingBottom(12).Row(row =>
                    {
                        row.RelativeItem().Text(data.Titel).FontSize(15).Medium();
                        row.RelativeItem().AlignRight().Text($"Stand {FormatDatum(data.GedrucktAm)} · {data.Zeilen.Count} Einträge")
                            .FontSize(9).FontColor(Briefkopf.FarbeGrauHell);
                    });

                    spalte.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            foreach (var _ in data.Spalten) columns.RelativeColumn();
                        });

                        table.Header(header =>
                        {
                            foreach (var spaltenName in data.Spalten)
                                header.Cell().Element(KopfZelle).Text(spaltenName).FontSize(schrift).Medium();
                        });

                        foreach (var zeile in data.Zeilen)
                        {
                            foreach (var zelle in zeile)
                                table.Cell().Element(KoerperZelle).Text(zelle).FontSize(schrift);
                        }
                    });
                });
            });
        }).GeneratePdf();
    }

    // --- Stammblätter -----------------------------------------------------------------

    /// <summary>
    /// Mitglieder- und Kundenstammblatt teilen sich denselben Aufbau: Briefkopf, Name,
    /// Untertitel, dann Abschnitte aus Bezeichnung-Wert-Zeilen. Beim Kunden kommt die
    /// Auftrittsliste dazu.
    ///
    /// **Kein Anschriftfeld.** Ein Stammblatt geht nicht in einen Umschlag, es ist ein
    /// Blatt für die eigene Akte - der feste Briefkopfbereich nach DIN 5008 wäre hier nur
    /// verschenkter Platz.
    /// </summary>
    private static void Stammblatt(
        VereinsdatenFuerDruck verein, string ueberschrift, string name, string? untertitel,
        IReadOnlyList<StammblattAbschnitt> abschnitte, DateTime gedrucktAm,
        Action<ColumnDescriptor>? nachDenAbschnitten,
        IDocumentContainer container)
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.MarginLeft(Briefkopf.RandMm, Unit.Millimetre);
            page.MarginTop(Briefkopf.RandMm, Unit.Millimetre);
            page.MarginRight(Briefkopf.RandMm, Unit.Millimetre);
            page.MarginBottom(72);
            // Etwas kleiner als die Briefdokumente: Das Blatt trägt viele kurze Zeilen und
            // soll auf eine Seite passen, nicht gut aussehen im Fensterumschlag.
            page.DefaultTextStyle(x => x.FontFamily(PdfSchriften.Familie).FontSize(9.5f).LineHeight(1.2f));
            page.Footer().Element(f => Briefkopf.Fusszeile(f, verein));

            page.Content().Column(spalte =>
            {
                spalte.Item().Element(e => Briefkopf.Kopf(e, verein, abstandUnten: 14));

                spalte.Item().PaddingBottom(2).Row(row =>
                {
                    row.RelativeItem().Text(ueberschrift).FontSize(15).Medium();
                    row.RelativeItem().AlignRight().Text($"Stand {FormatDatum(gedrucktAm)}")
                        .FontSize(9).FontColor(Briefkopf.FarbeGrauHell);
                });

                spalte.Item().Text(name).FontSize(15).Medium();
                if (!string.IsNullOrWhiteSpace(untertitel))
                    spalte.Item().Text(untertitel).FontSize(9).FontColor(Briefkopf.FarbeGrau);

                spalte.Item().PaddingTop(6).Column(inhalt =>
                {
                    // Ein Abschnitt ohne Zeilen wird ganz weggelassen - eine Ueberschrift
                    // "Aemter" ueber nichts sagt weniger als gar keine. Dieselbe Regel wie
                    // bei den optionalen Feldern des Spielauftrags.
                    foreach (var abschnitt in abschnitte.Where(a => a.Zeilen.Count > 0))
                        inhalt.Item().Element(e => Abschnitt(e, abschnitt));

                    nachDenAbschnitten?.Invoke(inhalt);
                });
            });
        });
    }

    /// <summary>
    /// Ein Abschnitt des Stammblatts. Enger gesetzt als die Tabellen der Briefdokumente:
    /// **Ein Stammblatt soll auf ein Blatt passen** - beim ersten Lauf standen vier Zeilen
    /// allein auf Seite zwei, und bei „alle Mitglieder" verdoppelte das den Stapel.
    ///
    /// Erzwungen wird es nicht: Wer viele Ämter und viel Ausrüstung hat, bekommt lieber
    /// eine zweite Seite als abgeschnittene Angaben.
    /// </summary>
    private static void Abschnitt(IContainer container, StammblattAbschnitt abschnitt) =>
        container.PaddingBottom(8).Column(spalte =>
        {
            spalte.Item().PaddingBottom(2).Text(abschnitt.Titel).FontSize(8.5f).Medium().FontColor(Briefkopf.FarbeGrau);
            spalte.Item().PaddingBottom(3).LineHorizontal(0.75f).LineColor(Colors.Grey.Darken1);

            spalte.Item().Table(table =>
            {
                table.ColumnsDefinition(columns => { columns.ConstantColumn(130); columns.RelativeColumn(); });
                foreach (var zeile in abschnitt.Zeilen)
                {
                    table.Cell().Element(StammblattZelle).Text(zeile.Bezeichnung).FontColor(Briefkopf.FarbeGrau);
                    table.Cell().Element(StammblattZelle).Text(zeile.Wert);
                }
            });
        });

    private static IContainer StammblattZelle(IContainer container) =>
        container.PaddingVertical(2.5f).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2);

    /// <summary>
    /// Ein Dokument mit einem Blatt je Datensatz - für einen, für eine Auswahl oder für
    /// alle. Die Menge ist kein Merkmal des Ausdrucks, sondern nur die Zahl der Seiten;
    /// deshalb gibt es keine zweite Methode für den Einzelfall.
    ///
    /// Mehrere `Page`-Aufrufe in EINEM Dokument, statt einzelne PDFs zusammenzukleben:
    /// Seitenzählung und Fußzeile laufen so von selbst durch.
    /// </summary>
    public byte[] RenderMitgliedStammblaetter(IReadOnlyList<MitgliedStammblattData> daten) =>
        Document.Create(container =>
        {
            foreach (var data in daten)
                Stammblatt(data.Verein, "Mitgliedsstammblatt", data.Name, data.Untertitel,
                    data.Abschnitte, data.GedrucktAm, nachDenAbschnitten: null, container);
        }).GeneratePdf();

    public byte[] RenderKundeStammblaetter(IReadOnlyList<KundeStammblattData> daten) =>
        Document.Create(container =>
        {
            foreach (var data in daten) KundeStammblatt(data, container);
        }).GeneratePdf();

    private static void KundeStammblatt(KundeStammblattData data, IDocumentContainer container) =>
        Stammblatt(
            data.Verein, "Kundenstammblatt", data.Name, data.Untertitel,
            data.Abschnitte, data.GedrucktAm,
            nachDenAbschnitten: spalte =>
            {
                if (data.Auftritte.Count == 0) return;
                spalte.Item().PaddingBottom(14).Column(block =>
                {
                    block.Item().PaddingBottom(3).Text("Auftritte").FontSize(9).Medium().FontColor(Briefkopf.FarbeGrau);
                    block.Item().PaddingBottom(5).LineHorizontal(0.75f).LineColor(Colors.Grey.Darken1);
                    block.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(70); columns.RelativeColumn();
                            columns.ConstantColumn(90); columns.ConstantColumn(70);
                        });
                        foreach (var a in data.Auftritte)
                        {
                            table.Cell().Element(TabellenZelle).Text(FormatDatum(a.Datum));
                            table.Cell().Element(TabellenZelle).Text(a.Bezeichnung);
                            table.Cell().Element(TabellenZelle).Text(a.Status).FontColor(Briefkopf.FarbeGrau);
                            table.Cell().Element(TabellenZelle).AlignRight().Text(a.Preis);
                        }
                    });
                });
            }, container);

    private static void Unterschriftenfeld(IContainer container, string beschriftung) =>
        container.PaddingTop(30).Column(spalte =>
        {
            spalte.Item().PaddingBottom(2).LineHorizontal(0.75f).LineColor(Colors.Grey.Darken1);
            spalte.Item().Text(beschriftung).FontSize(8.5f);
        });

    private static IContainer TabellenZelle(IContainer container) =>
        container.PaddingVertical(4).BorderBottom(0.75f).BorderColor(Colors.Grey.Lighten2);

    private static IContainer KopfZelle(IContainer container) =>
        container.PaddingVertical(3).BorderBottom(1).BorderColor(Colors.Grey.Darken1);

    private static IContainer KoerperZelle(IContainer container) =>
        container.PaddingVertical(3).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2);

    private static string? UhrzeitZusatz(string? uhrzeit) => string.IsNullOrWhiteSpace(uhrzeit) ? null : $"{uhrzeit} Uhr";

    private static string FormatEuro(int cent) => $"{(cent / 100m).ToString("F2", CultureInfo.InvariantCulture).Replace('.', ',')} €";

    private static string FormatDatum(DateTime datum) => Datumsformat.Tagesdatum(datum);

    /// <summary>
    /// Das Ausstellungsdatum (<see cref="RechnungPdfData.Rechnungsdatum"/>, aus
    /// <c>Rechnung.CreatedAt</c>) ist ein echter UTC-Zeitstempel - anders als
    /// <see cref="SpielauftragTerminDaten.Datum"/>/<see cref="RechnungTerminDaten.Datum"/>,
    /// die als UTC-Mitternacht eines Kalendertags stehen und deshalb unveraendert formatiert
    /// werden duerfen (ZeitstempelKonvention). Ein Zeitstempel muss dagegen ausdruecklich nach
    /// Europe/Berlin konvertiert werden, bevor der Kalendertag daraus gelesen wird - sonst
    /// zeigt eine kurz nach Mitternacht (Berlin) erstellte Rechnung noch den Vortag
    /// (§ 14 Abs. 4 Nr. 3 UStG: das Ausstellungsdatum ist Pflichtangabe und muss stimmen).
    /// Gespeichert bleibt UTC, konvertiert wird erst hier beim Drucken. SpecifyKind statt
    /// Verlass auf den ankommenden Kind: ein von Hand gebauter DateTime-Wert traegt haeufig
    /// Unspecified, meint hier aber denselben UTC-Zeitpunkt.
    /// </summary>
    private static string FormatAusstellungsdatum(DateTime erstelltUtc) =>
        FormatDatum(Zeitzone.NachBerlin(erstelltUtc));
}
