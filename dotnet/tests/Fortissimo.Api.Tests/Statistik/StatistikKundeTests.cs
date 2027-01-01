using Fortissimo.Api.Statistik;
using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Tests.Statistik;

/// Portiert backend/src/statistik/statistik-kunde.spec.ts gegen die reine Funktion
/// StatistikKunde.Berechnen. Die Liste muss - wie im TS-Original per `orderBy: {datum:
/// 'asc'}` - bereits aufsteigend sortiert hereinkommen (siehe StatistikKunde.Berechnen).
public class StatistikKundeTests
{
    private static TerminKundeStatistikEingabe Termin(DateTime datum, TerminStatus status, int? preisCent, string terminart = "Auftritt",
        RechnungStatus? rechnung = RechnungStatus.BEZAHLT) =>
        new(datum, status, preisCent, terminart, rechnung);

    [Test]
    public void Zaehlt_Termine_nach_Status_und_rechnet_den_Umsatz_nur_aus_durchgefuehrten()
    {
        var termine = new List<TerminKundeStatistikEingabe>
        {
            Termin(new DateTime(2024, 5, 1), TerminStatus.DURCHGEFUEHRT, 20000),
            Termin(new DateTime(2024, 6, 1), TerminStatus.DURCHGEFUEHRT, 15000),
            // Bestätigt, aber noch nicht durchgeführt - kein Umsatz.
            Termin(new DateTime(2026, 9, 1), TerminStatus.BESTAETIGT, 30000),
            Termin(new DateTime(2024, 7, 1), TerminStatus.STORNIERT, 20000),
        };

        var result = StatistikKunde.Berechnen(termine);

        Assert.That(result.AnzahlTermine, Is.EqualTo(4));
        Assert.That(result.Durchgefuehrt, Is.EqualTo(2));
        Assert.That(result.Storniert, Is.EqualTo(1));
        Assert.That(result.UmsatzGesamtCent, Is.EqualTo(35000));
    }

    [Test]
    public void Schluesselt_nach_Jahr_und_Terminart_auf()
    {
        var termine = new List<TerminKundeStatistikEingabe>
        {
            Termin(new DateTime(2023, 5, 1), TerminStatus.DURCHGEFUEHRT, 10000, "Umzug"),
            Termin(new DateTime(2024, 5, 1), TerminStatus.DURCHGEFUEHRT, 20000, "Auftritt"),
            Termin(new DateTime(2024, 6, 1), TerminStatus.DURCHGEFUEHRT, null, "Auftritt"),
        };

        var result = StatistikKunde.Berechnen(termine);

        Assert.That(result.JeJahr, Is.EqualTo(new List<JahresAuftragEintrag> { new(2023, 1, 10000), new(2024, 2, 20000) }));
        // Häufigste Terminart zuerst.
        Assert.That(result.JeTerminart, Is.EqualTo(new List<VerteilungsEintrag> { new("Auftritt", 2), new("Umzug", 1) }));
    }

    [Test]
    public void Liefert_ersten_und_letzten_Termin_bei_leerer_Liste_null()
    {
        var termine = new List<TerminKundeStatistikEingabe>
        {
            Termin(new DateTime(2023, 5, 1), TerminStatus.DURCHGEFUEHRT, null),
            Termin(new DateTime(2025, 8, 15), TerminStatus.BESTAETIGT, null),
        };

        var result = StatistikKunde.Berechnen(termine);
        Assert.That(result.ErsterTermin, Is.EqualTo("2023-05-01T00:00:00.000Z"));
        Assert.That(result.LetzterTermin, Is.EqualTo("2025-08-15T00:00:00.000Z"));

        var leer = StatistikKunde.Berechnen([]);
        Assert.That(leer.ErsterTermin, Is.Null);
        Assert.That(leer.LetzterTermin, Is.Null);
        Assert.That(leer.AnzahlTermine, Is.EqualTo(0));
    }

    [Test]
    public void Kunde_Umsatz_folgt_der_Einnahmeregel()
    {
        var result = StatistikKunde.Berechnen(
            [Termin(new DateTime(2024, 5, 1), TerminStatus.DURCHGEFUEHRT, 20000, rechnung: null)]);

        Assert.That(result.Durchgefuehrt, Is.EqualTo(1));
        Assert.That(result.UmsatzGesamtCent, Is.EqualTo(0));
    }
}
