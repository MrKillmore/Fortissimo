using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Statistik;

/// Eine Zusage, wie StatistikService sie laedt - bereits eingeschraenkt auf
/// statistikfaehige Terminarten; die Einschraenkung steckt in der Abfrage, nicht hier.
public sealed record ZusageZuverlaessigkeitEingabe(
    int TerminId, int MitgliedId, ZusageStatus Status, TerminStatus TerminStatus, string MitgliedName,
    /// Nicht ausgetreten und nimmt an Spielterminen teil - vom Aufrufer vorberechnet,
    /// damit die reine Funktion keine Mitglied-Entitaet braucht.
    bool MitgliedAktiv);

/// <summary>Reine Funktion: Zusage- und No-Show-Quoten aus einer Menge von Zusagen.</summary>
public static class StatistikZuverlaessigkeit
{
    private readonly record struct GesamtQuoten(QuoteEintrag Zusage, QuoteEintrag NoShow);

    private static GesamtQuoten ZaehleGesamt(IReadOnlyList<ZusageZuverlaessigkeitEingabe> zusagen, IReadOnlySet<(int TerminId, int MitgliedId)> anwesenheitSet)
    {
        var zugesagt = 0;
        var noShowZaehler = 0;
        var noShowNenner = 0;

        foreach (var zusage in zusagen)
        {
            if (zusage.Status != ZusageStatus.ZUGESAGT) continue;
            zugesagt += 1;
            noShowNenner += 1;
            if (!anwesenheitSet.Contains((zusage.TerminId, zusage.MitgliedId))) noShowZaehler += 1;
        }

        return new GesamtQuoten(Zaehlregeln.Quote(zugesagt, zusagen.Count), Zaehlregeln.Quote(noShowZaehler, noShowNenner));
    }

    public static ZuverlaessigkeitStatistikDto Berechnen(
        IReadOnlyList<ZusageZuverlaessigkeitEingabe> alleZusagen, IReadOnlySet<(int TerminId, int MitgliedId)> anwesenheitSet)
    {
        // Die Aufschluesselung je Mitglied zeigt nur, wer heute zaehlt: aktive Mitglieder,
        // die an Spielterminen teilnehmen. Ausgetretene und Passive stuenden sonst als
        // unzuverlaessig da, obwohl sie gar nicht mehr (oder nie) gefragt sind.
        // Nur durchgefuehrte Termine: Eine offene Anfrage fuer die Zukunft ist noch keine Absage.
        alleZusagen = alleZusagen.Where(z => z.TerminStatus.IstDurchgefuehrt()).ToList();

        var aktiveSpielerZusagen = alleZusagen.Where(z => z.MitgliedAktiv).ToList();

        var namenJeMitglied = new Dictionary<int, string>();
        var zusageNennerJeMitglied = new Dictionary<int, int>();
        var zusageZaehlerJeMitglied = new Dictionary<int, int>();
        var noShowNennerJeMitglied = new Dictionary<int, int>();
        var noShowZaehlerJeMitglied = new Dictionary<int, int>();

        foreach (var zusage in aktiveSpielerZusagen)
        {
            namenJeMitglied[zusage.MitgliedId] = zusage.MitgliedName;
            zusageNennerJeMitglied[zusage.MitgliedId] = zusageNennerJeMitglied.GetValueOrDefault(zusage.MitgliedId) + 1;

            if (zusage.Status == ZusageStatus.ZUGESAGT)
            {
                zusageZaehlerJeMitglied[zusage.MitgliedId] = zusageZaehlerJeMitglied.GetValueOrDefault(zusage.MitgliedId) + 1;

                noShowNennerJeMitglied[zusage.MitgliedId] = noShowNennerJeMitglied.GetValueOrDefault(zusage.MitgliedId) + 1;
                if (!anwesenheitSet.Contains((zusage.TerminId, zusage.MitgliedId)))
                    noShowZaehlerJeMitglied[zusage.MitgliedId] = noShowZaehlerJeMitglied.GetValueOrDefault(zusage.MitgliedId) + 1;
            }
        }

        var aktiveSpieler = ZaehleGesamt(aktiveSpielerZusagen, anwesenheitSet);
        var alle = ZaehleGesamt(alleZusagen, anwesenheitSet);

        return new ZuverlaessigkeitStatistikDto(
            aktiveSpieler.Zusage,
            alle.Zusage,
            Zaehlregeln.NachQuote(zusageNennerJeMitglied.Select(kv => new MitgliedQuoteEintrag(
                kv.Key, namenJeMitglied[kv.Key], zusageZaehlerJeMitglied.GetValueOrDefault(kv.Key), kv.Value,
                kv.Value > 0 ? (double)zusageZaehlerJeMitglied.GetValueOrDefault(kv.Key) / kv.Value : null))).ToList(),
            aktiveSpieler.NoShow,
            alle.NoShow,
            Zaehlregeln.NachQuote(noShowNennerJeMitglied.Select(kv => new MitgliedQuoteEintrag(
                kv.Key, namenJeMitglied[kv.Key], noShowZaehlerJeMitglied.GetValueOrDefault(kv.Key), kv.Value,
                kv.Value > 0 ? (double)noShowZaehlerJeMitglied.GetValueOrDefault(kv.Key) / kv.Value : null))).ToList());
    }
}
