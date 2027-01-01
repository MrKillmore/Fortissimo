using Fortissimo.Api.Statistik;
using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Tests.Statistik;

/// Portiert backend/src/statistik/statistik-termine.spec.ts woertlich gegen die reine
/// Funktion StatistikTermine.Berechnen - keine Datenbank.
public class StatistikTermineTests
{
    private static TerminStatistikEingabe Termin(
        int id, string bezeichnung, DateTime datum, bool oeffentlich, int? preisCent, string terminart,
        IReadOnlyList<MindestbesetzungEingabe>? mindestbesetzung = null, IReadOnlyList<ZusageMitgliedEingabe>? zusagen = null,
        TerminStatus status = TerminStatus.DURCHGEFUEHRT, RechnungStatus? rechnung = RechnungStatus.BEZAHLT) =>
        new(id, bezeichnung, datum, oeffentlich, preisCent, terminart, mindestbesetzung ?? [], zusagen ?? [], status, rechnung);

    [Test]
    public void Aggregiert_Anzahl_je_Terminart_und_oeffentlich_intern()
    {
        var termine = new List<TerminStatistikEingabe>
        {
            Termin(1, "A", new DateTime(2026, 1, 1), true, null, "Konzert"),
            Termin(2, "B", new DateTime(2026, 2, 1), false, null, "Konzert"),
            Termin(3, "C", new DateTime(2026, 3, 1), true, null, "Probenwochenende"),
        };

        var result = StatistikTermine.Berechnen(termine, []);

        Assert.That(result.AnzahlNachTerminart, Does.Contain(new VerteilungsEintrag("Konzert", 2)));
        Assert.That(result.AnzahlNachTerminart, Does.Contain(new VerteilungsEintrag("Probenwochenende", 1)));
        Assert.That(result.AnzahlOeffentlichVsIntern, Is.EqualTo(new OeffentlichVsInternDto(2, 1)));
    }

    [Test]
    public void Gruppiert_Termin_Entwicklung_nach_Jahr_sortiert_aufsteigend()
    {
        var termine = new List<TerminStatistikEingabe>
        {
            Termin(1, "A", new DateTime(2027, 5, 1), true, null, "X"),
            Termin(2, "B", new DateTime(2025, 5, 1), true, null, "X"),
            Termin(3, "C", new DateTime(2025, 6, 1), true, null, "X"),
        };

        var result = StatistikTermine.Berechnen(termine, []);

        Assert.That(result.TerminEntwicklungJeJahr, Is.EqualTo(new List<JahresAnzahlEintrag> { new(2025, 2), new(2027, 1) }));
    }

    [Test]
    public void Zaehlt_Einnahmen_nur_fuer_Termine_mit_gesetztem_Preis_gesamt_und_je_Terminart()
    {
        var termine = new List<TerminStatistikEingabe>
        {
            Termin(1, "A", new DateTime(2026, 1, 1), true, 10000, "Konzert"),
            Termin(2, "B", new DateTime(2026, 1, 1), true, null, "Konzert"),
            Termin(3, "C", new DateTime(2026, 1, 1), true, 5000, "Hochzeit"),
        };

        var result = StatistikTermine.Berechnen(termine, []);

        Assert.That(result.EinnahmenGesamtCent, Is.EqualTo(15000));
        Assert.That(result.EinnahmenJeTerminartCent, Does.Contain(new TerminartUmsatzEintrag("Konzert", 10000)));
        Assert.That(result.EinnahmenJeTerminartCent, Does.Contain(new TerminartUmsatzEintrag("Hochzeit", 5000)));
    }

    [Test]
    public void Besetzungsgrad_zugesagtes_Mitglied_zaehlt_ueber_jede_seiner_Instrumentenzuordnungen()
    {
        var termine = new List<TerminStatistikEingabe>
        {
            Termin(1, "Konzert mit Mindestbesetzung", new DateTime(2026, 1, 1), true, null, "Konzert",
                mindestbesetzung: [new MindestbesetzungEingabe(7, "Kleine Trommel", 1, 2)],
                zusagen:
                [
                    new ZusageMitgliedEingabe(1, [new InstrumentenzuordnungEingabe(7, 1)]),
                    new ZusageMitgliedEingabe(2, [new InstrumentenzuordnungEingabe(9, 1)]),
                ]),
            Termin(2, "Termin ohne Mindestbesetzung", new DateTime(2026, 2, 1), true, null, "Grillfest"),
        };

        var result = StatistikTermine.Berechnen(termine, []);

        Assert.That(result.Besetzungsgrad, Has.Count.EqualTo(1));
        var erwartet = new BesetzungsgradEintrag(
            1, "Konzert mit Mindestbesetzung", new DateTime(2026, 1, 1),
            [new BesetzungsgradZeile(7, "Kleine Trommel", 1, 2, 1, false)], false);
        AssertBesetzungsgradEintragGleich(result.Besetzungsgrad[0], erwartet);
    }

    [Test]
    public void Besetzungsgrad_genug_zugesagte_passende_Mitglieder_ergibt_erfuellt()
    {
        var termine = new List<TerminStatistikEingabe>
        {
            Termin(1, "Konzert mit erfüllter Mindestbesetzung", new DateTime(2026, 1, 1), true, null, "Konzert",
                mindestbesetzung: [new MindestbesetzungEingabe(7, "Kleine Trommel", 1, 2)],
                zusagen:
                [
                    new ZusageMitgliedEingabe(1, [new InstrumentenzuordnungEingabe(7, 1)]),
                    new ZusageMitgliedEingabe(2, [new InstrumentenzuordnungEingabe(7, 1)]),
                ]),
        };

        var result = StatistikTermine.Berechnen(termine, []);

        var erwartet = new BesetzungsgradEintrag(
            1, "Konzert mit erfüllter Mindestbesetzung", new DateTime(2026, 1, 1),
            [new BesetzungsgradZeile(7, "Kleine Trommel", 1, 2, 2, true)], true);
        Assert.That(result.Besetzungsgrad, Has.Count.EqualTo(1));
        AssertBesetzungsgradEintragGleich(result.Besetzungsgrad[0], erwartet);
    }

    /// <see cref="BesetzungsgradEintrag"/> traegt eine <c>List&lt;BesetzungsgradZeile&gt;</c> -
    /// records vergleichen Listeneigenschaften per Referenz (List&lt;T&gt; ueberschreibt
    /// Equals nicht), ein direktes Is.EqualTo() auf den ganzen Eintrag waere deshalb immer
    /// falsch, sobald die Liste selbst aus einer neuen Instanz stammt. Zeilen deshalb separat
    /// vergleichen - dort greift NUnits eigene, IEnumerable-bewusste Tiefenpruefung.
    private static void AssertBesetzungsgradEintragGleich(BesetzungsgradEintrag tatsaechlich, BesetzungsgradEintrag erwartet)
    {
        Assert.That(tatsaechlich.TerminId, Is.EqualTo(erwartet.TerminId));
        Assert.That(tatsaechlich.Bezeichnung, Is.EqualTo(erwartet.Bezeichnung));
        Assert.That(tatsaechlich.Datum, Is.EqualTo(erwartet.Datum));
        Assert.That(tatsaechlich.VollstaendigBesetzt, Is.EqualTo(erwartet.VollstaendigBesetzt));
        Assert.That(tatsaechlich.Zeilen, Is.EqualTo(erwartet.Zeilen));
    }

    [Test]
    public void Besetzungsgrad_ein_Mitglied_mit_zwei_Zuordnungen_besetzt_nicht_zwei_Zeilen_gleichzeitig()
    {
        var termine = new List<TerminStatistikEingabe>
        {
            Termin(1, "Konzert mit zwei Positionen", new DateTime(2026, 1, 1), true, null, "Konzert",
                mindestbesetzung:
                [
                    new MindestbesetzungEingabe(7, "Kleine Trommel", 1, 1),
                    new MindestbesetzungEingabe(9, "Große Trommel", 1, 1),
                ],
                zusagen: [new ZusageMitgliedEingabe(1, [new InstrumentenzuordnungEingabe(7, 1), new InstrumentenzuordnungEingabe(9, 1)])]),
        };

        var result = StatistikTermine.Berechnen(termine, []);

        Assert.That(result.Besetzungsgrad, Has.Count.EqualTo(1));
        var eintrag = result.Besetzungsgrad[0];
        Assert.That(eintrag.VollstaendigBesetzt, Is.False);
        Assert.That(eintrag.Zeilen, Has.Count.EqualTo(2));
        Assert.That(eintrag.Zeilen.All(z => z.Zugesagt == 1), Is.True);
        Assert.That(eintrag.Zeilen.Count(z => z.Erfuellt), Is.EqualTo(1));
    }

    [Test]
    public void Besetzungsgrad_zwei_Mitglieder_mit_je_zwei_Zuordnungen_decken_beide_Zeilen_ab()
    {
        var termine = new List<TerminStatistikEingabe>
        {
            Termin(1, "Konzert mit zwei Positionen, ausreichend besetzt", new DateTime(2026, 1, 1), true, null, "Konzert",
                mindestbesetzung:
                [
                    new MindestbesetzungEingabe(7, "Kleine Trommel", 1, 1),
                    new MindestbesetzungEingabe(9, "Große Trommel", 1, 1),
                ],
                zusagen:
                [
                    new ZusageMitgliedEingabe(1, [new InstrumentenzuordnungEingabe(7, 1), new InstrumentenzuordnungEingabe(9, 1)]),
                    new ZusageMitgliedEingabe(2, [new InstrumentenzuordnungEingabe(7, 1), new InstrumentenzuordnungEingabe(9, 1)]),
                ]),
        };

        var result = StatistikTermine.Berechnen(termine, []);

        Assert.That(result.Besetzungsgrad, Has.Count.EqualTo(1));
        var eintrag = result.Besetzungsgrad[0];
        Assert.That(eintrag.VollstaendigBesetzt, Is.True);
        Assert.That(eintrag.Zeilen.All(z => z.Erfuellt), Is.True);
    }

    [Test]
    public void Termine_zaehlen_nur_durchgefuehrte()
    {
        var zeilen = new List<MindestbesetzungEingabe> { new(7, "Kleine Trommel", 1, 1) };
        var termine = new[] { TerminStatus.BESTAETIGT, TerminStatus.STORNIERT, TerminStatus.ABGESCHLOSSEN }
            .Select((s, i) => Termin(i + 1, "T", new DateTime(2026, 1, 1), true, 100, "X", zeilen, status: s))
            .ToList();

        var result = StatistikTermine.Berechnen(termine, []);

        Assert.That(result.AnzahlNachTerminart.Sum(e => e.Anzahl), Is.EqualTo(1));
        Assert.That(result.Besetzungsgrad, Has.Count.EqualTo(1));
        Assert.That(result.EinnahmenGesamtCent, Is.EqualTo(100));
    }

    [Test]
    public void Einnahmen_je_Terminart_absteigend()
    {
        var termine = new List<TerminStatistikEingabe>
        {
            Termin(1, "A", new DateTime(2026, 1, 1), true, 100, "A"),
            Termin(2, "B", new DateTime(2026, 1, 1), true, 300, "B"),
            Termin(3, "C", new DateTime(2026, 1, 1), true, 200, "C"),
        };

        var result = StatistikTermine.Berechnen(termine, []);

        Assert.That(result.EinnahmenJeTerminartCent.Select(e => e.SummeCent), Is.EqualTo(new[] { 300, 200, 100 }));
    }

    [Test]
    public void Liefert_Kundenentwicklung_nach_Status_und_Anlagejahr()
    {
        var kunden = new List<KundeStatistikEingabe>
        {
            new(KundeStatus.ERSTANFRAGE, new DateTime(2026, 3, 1)),
            new(KundeStatus.KUNDE, new DateTime(2025, 1, 1)),
            new(KundeStatus.KUNDE, new DateTime(2025, 6, 1)),
        };

        var result = StatistikTermine.Berechnen([], kunden);

        Assert.That(result.Kundenentwicklung.AktuellNachStatus, Is.EqualTo(new KundenStatusVerteilungDto(1, 2)));
        Assert.That(result.Kundenentwicklung.NeuanfragenJeJahr, Is.EqualTo(new List<JahresAnzahlEintrag> { new(2025, 2), new(2026, 1) }));
    }
}
