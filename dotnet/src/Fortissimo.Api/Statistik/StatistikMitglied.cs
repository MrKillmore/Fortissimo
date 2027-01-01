using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Statistik;

/// Eine Zusage eines einzelnen Mitglieds, wie StatistikService sie laedt - `mitgliedId`
/// steckt bereits im Filter der Abfrage, ebenso `terminart.fuerStatistik`.
public sealed record ZusageMitgliedStatistikEingabe(int TerminId, ZusageStatus Status, TerminStatus TerminStatus, DateTime TerminDatum);

/// <summary>
/// Zusage-Verhalten eines einzelnen Mitglieds - reine Funktion, keine DB-Zugriffe. Die
/// moeglichen Auftritte sind die durchgefuehrten Termine mit Anfrage.
/// </summary>
public static class StatistikMitglied
{
    public static MitgliedZusageStatistikDto Berechnen(IReadOnlyList<ZusageMitgliedStatistikEingabe> zusagen, IReadOnlySet<int> anwesenheitTerminIds)
    {
        var zugesagt = 0;
        var abgesagt = 0;
        var offen = 0;
        var durchgefuehrt = 0;
        var teilgenommen = 0;
        var nichtErschienen = 0;

        var jeJahr = new Dictionary<int, (int Moeglich, int Zugesagt, int Teilgenommen)>();

        var gezaehlt = zusagen.Where(z => z.TerminStatus.IstDurchgefuehrt()).ToList();

        foreach (var zusage in gezaehlt)
        {
            var jahr = zusage.TerminDatum.Year;
            var eintrag = jeJahr.GetValueOrDefault(jahr);
            eintrag.Moeglich += 1;

            durchgefuehrt += 1;

            var warAnwesend = anwesenheitTerminIds.Contains(zusage.TerminId);
            if (warAnwesend)
            {
                teilgenommen += 1;
                eintrag.Teilgenommen += 1;
            }

            if (zusage.Status == ZusageStatus.ZUGESAGT)
            {
                zugesagt += 1;
                eintrag.Zugesagt += 1;
                if (!warAnwesend) nichtErschienen += 1;
            }
            else if (zusage.Status == ZusageStatus.ABGESAGT)
            {
                abgesagt += 1;
            }
            else
            {
                offen += 1;
            }

            jeJahr[jahr] = eintrag;
        }

        var moeglich = gezaehlt.Count;

        return new MitgliedZusageStatistikDto(
            moeglich, zugesagt, abgesagt, offen, durchgefuehrt, teilgenommen,
            moeglich > 0 ? (double)zugesagt / moeglich : null,
            durchgefuehrt > 0 ? (double)teilgenommen / durchgefuehrt : null,
            nichtErschienen,
            jeJahr.OrderBy(kv => kv.Key)
                .Select(kv => new JahresZusageEintrag(kv.Key, kv.Value.Moeglich, kv.Value.Zugesagt, kv.Value.Teilgenommen))
                .ToList());
    }
}
