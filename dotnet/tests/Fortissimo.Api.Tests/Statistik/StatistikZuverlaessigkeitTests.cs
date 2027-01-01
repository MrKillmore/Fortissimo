using Fortissimo.Api.Statistik;
using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Tests.Statistik;

/// Portiert backend/src/statistik/statistik-zuverlaessigkeit.spec.ts gegen die reine
/// Funktion StatistikZuverlaessigkeit.Berechnen. Die Einschraenkung auf statistikfaehige
/// Terminarten steckt im TS-Original in der `findMany`-Abfrage, hier also im Loader
/// (StatistikService), nicht in dieser Funktion - deshalb kein Gegenstueck zum
/// "betrachtet nur ... statistikfähiger Terminarten"-Test aus der TS-Spec.
public class StatistikZuverlaessigkeitTests
{
    private static readonly HashSet<(int, int)> KeineAnwesenheiten = [];

    [Test]
    public void Berechnet_die_Zusage_Quote_gesamt_ueber_alle_Zusage_Status()
    {
        var zusagen = new List<ZusageZuverlaessigkeitEingabe>
        {
            new(1, 1, ZusageStatus.ZUGESAGT, TerminStatus.DURCHGEFUEHRT, "Anna Muster", true),
            new(2, 1, ZusageStatus.ABGESAGT, TerminStatus.DURCHGEFUEHRT, "Anna Muster", true),
            new(3, 1, ZusageStatus.OFFEN, TerminStatus.DURCHGEFUEHRT, "Anna Muster", true),
        };

        var result = StatistikZuverlaessigkeit.Berechnen(zusagen, KeineAnwesenheiten);

        Assert.That(result.ZusageQuoteGesamt, Is.EqualTo(new QuoteEintrag(1, 3, 1.0 / 3)));
    }

    [Test]
    public void Trennt_die_Gesamtquote_der_aktiven_Spieler_von_der_Quote_ueber_alles()
    {
        var zusagen = new List<ZusageZuverlaessigkeitEingabe>
        {
            new(1, 1, ZusageStatus.ZUGESAGT, TerminStatus.DURCHGEFUEHRT, "Anna Muster", true),
            new(2, 1, ZusageStatus.ABGESAGT, TerminStatus.DURCHGEFUEHRT, "Anna Muster", true),
            new(3, 2, ZusageStatus.ABGESAGT, TerminStatus.DURCHGEFUEHRT, "Paul Passiv", false),
            new(4, 3, ZusageStatus.ABGESAGT, TerminStatus.DURCHGEFUEHRT, "Alt Weg", false),
        };

        var result = StatistikZuverlaessigkeit.Berechnen(zusagen, KeineAnwesenheiten);

        // Aktive Spieler: nur Annas zwei Zusagen.
        Assert.That(result.ZusageQuoteGesamt, Is.EqualTo(new QuoteEintrag(1, 2, 0.5)));
        // Ueber alles: auch Passive und Ausgetretene.
        Assert.That(result.ZusageQuoteGesamtAlle, Is.EqualTo(new QuoteEintrag(1, 4, 0.25)));
        // Je Mitglied nur die aktive Spielerin.
        Assert.That(result.ZusageQuoteJeMitglied, Has.Count.EqualTo(1));
        Assert.That(result.ZusageQuoteJeMitglied[0].Name, Is.EqualTo("Anna Muster"));
    }

    [Test]
    public void Liefert_quote_null_statt_Division_durch_0_wenn_keine_Zusagen_existieren()
    {
        var result = StatistikZuverlaessigkeit.Berechnen([], KeineAnwesenheiten);

        Assert.That(result.ZusageQuoteGesamt, Is.EqualTo(new QuoteEintrag(0, 0, null)));
    }

    [Test]
    public void Berechnet_die_No_Show_Quote_nur_fuer_Zusagen_zu_DURCHGEFUEHRT_Terminen()
    {
        var zusagen = new List<ZusageZuverlaessigkeitEingabe>
        {
            // zugesagt + durchgeführt + KEINE Anwesenheit -> No-Show
            new(1, 1, ZusageStatus.ZUGESAGT, TerminStatus.DURCHGEFUEHRT, "Anna Muster", true),
            // zugesagt + durchgeführt + Anwesenheit -> kein No-Show
            new(2, 1, ZusageStatus.ZUGESAGT, TerminStatus.DURCHGEFUEHRT, "Anna Muster", true),
            // zugesagt, aber Termin noch nicht durchgeführt -> zählt nicht in den Nenner
            new(3, 1, ZusageStatus.ZUGESAGT, TerminStatus.BESTAETIGT, "Anna Muster", true),
        };
        var anwesenheiten = new HashSet<(int, int)> { (2, 1) };

        var result = StatistikZuverlaessigkeit.Berechnen(zusagen, anwesenheiten);

        Assert.That(result.NoShowQuoteGesamt, Is.EqualTo(new QuoteEintrag(1, 2, 0.5)));
    }

    [Test]
    public void Schluesselt_Zusage_und_No_Show_Quote_je_Mitglied_auf()
    {
        var zusagen = new List<ZusageZuverlaessigkeitEingabe>
        {
            new(1, 1, ZusageStatus.ZUGESAGT, TerminStatus.DURCHGEFUEHRT, "Anna Muster", true),
            new(2, 2, ZusageStatus.ABGESAGT, TerminStatus.DURCHGEFUEHRT, "Bert Beispiel", true),
        };

        var result = StatistikZuverlaessigkeit.Berechnen(zusagen, KeineAnwesenheiten);

        Assert.That(result.ZusageQuoteJeMitglied, Does.Contain(new MitgliedQuoteEintrag(1, "Anna Muster", 1, 1, 1)));
        Assert.That(result.ZusageQuoteJeMitglied, Does.Contain(new MitgliedQuoteEintrag(2, "Bert Beispiel", 0, 1, 0)));
        Assert.That(result.NoShowQuoteJeMitglied, Is.EqualTo(new List<MitgliedQuoteEintrag> { new(1, "Anna Muster", 1, 1, 1) }));
    }

    [Test]
    public void Schliesst_ausgetretene_Mitglieder_von_allen_Quoten_aus()
    {
        var zusagen = new List<ZusageZuverlaessigkeitEingabe>
        {
            new(1, 1, ZusageStatus.ZUGESAGT, TerminStatus.DURCHGEFUEHRT, "Anna Muster", true),
            new(2, 2, ZusageStatus.ZUGESAGT, TerminStatus.DURCHGEFUEHRT, "Bert Beispiel", false),
        };

        var result = StatistikZuverlaessigkeit.Berechnen(zusagen, KeineAnwesenheiten);

        Assert.That(result.ZusageQuoteGesamt, Is.EqualTo(new QuoteEintrag(1, 1, 1)));
        Assert.That(result.ZusageQuoteJeMitglied, Is.EqualTo(new List<MitgliedQuoteEintrag> { new(1, "Anna Muster", 1, 1, 1) }));
    }

    [Test]
    public void Zuverlaessigkeit_ignoriert_nicht_durchgefuehrte()
    {
        var zusagen = new List<ZusageZuverlaessigkeitEingabe>
        {
            new(1, 1, ZusageStatus.OFFEN, TerminStatus.BESTAETIGT, "Anna Muster", true),
            new(2, 1, ZusageStatus.ZUGESAGT, TerminStatus.DURCHGEFUEHRT, "Anna Muster", true),
        };

        var result = StatistikZuverlaessigkeit.Berechnen(zusagen, KeineAnwesenheiten);

        Assert.That(result.ZusageQuoteGesamt, Is.EqualTo(new QuoteEintrag(1, 1, 1)));
        Assert.That(result.ZusageQuoteGesamtAlle, Is.EqualTo(new QuoteEintrag(1, 1, 1)));
    }

    [Test]
    public void Mitgliederlisten_sind_nach_Quote_Anzahl_und_Name_sortiert()
    {
        ZusageZuverlaessigkeitEingabe Satz(int termin, int mitglied, ZusageStatus status, string name) =>
            new(termin, mitglied, status, TerminStatus.DURCHGEFUEHRT, name, true);
        var zusagen = new List<ZusageZuverlaessigkeitEingabe>
        {
            Satz(1, 1, ZusageStatus.ZUGESAGT, "Halb"), Satz(2, 1, ZusageStatus.ABGESAGT, "Halb"),
            Satz(1, 2, ZusageStatus.ZUGESAGT, "Einmal"),
            Satz(1, 3, ZusageStatus.ZUGESAGT, "Dreimal"), Satz(2, 3, ZusageStatus.ZUGESAGT, "Dreimal"), Satz(3, 3, ZusageStatus.ZUGESAGT, "Dreimal"),
            Satz(1, 4, ZusageStatus.ZUGESAGT, "Ärger"),
        };

        var result = StatistikZuverlaessigkeit.Berechnen(zusagen, KeineAnwesenheiten);

        Assert.That(result.ZusageQuoteJeMitglied.Select(m => m.Name), Is.EqualTo(new[] { "Dreimal", "Ärger", "Einmal", "Halb" }));
        Assert.That(result.NoShowQuoteJeMitglied.Select(m => m.Name), Is.EqualTo(new[] { "Dreimal", "Ärger", "Einmal", "Halb" }));
    }
}
