using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Statistik;

/// <summary>Provides the key figures per calendar year without accessing the database.</summary>
public static class StatistikJahre
{
    /// <summary>Calculates one entry per year with data, plus the current year.</summary>
    /// <param name="termine">All appointments.</param>
    /// <param name="zusagen">The invitations of appointment types that count for statistics.</param>
    /// <param name="anwesenheiten">Who attended which appointment.</param>
    /// <param name="mitglieder">Entry and exit dates of all members.</param>
    /// <param name="heute">Today in German local time.</param>
    /// <returns>The entries, newest year first.</returns>
    public static List<JahresUeberblickDto> Berechnen(
        IReadOnlyList<JahrTerminEingabe> termine, IReadOnlyList<JahrZusageEingabe> zusagen,
        IReadOnlySet<(int TerminId, int MitgliedId)> anwesenheiten,
        IReadOnlyList<(DateTime? Eintritt, DateTime? Austritt)> mitglieder, DateTime heute)
    {
        var durchgefuehrt = termine.Where(t => t.Status.IstDurchgefuehrt()).ToLookup(t => t.Datum.Year);
        var saetze = zusagen.Where(z => z.TerminStatus.IstDurchgefuehrt()).ToLookup(z => z.Jahr);
        var eintritte = BisHeute(mitglieder.Select(m => m.Eintritt), heute);
        var austritte = BisHeute(mitglieder.Select(m => m.Austritt), heute);

        return durchgefuehrt.Select(g => g.Key)
            .Concat(eintritte.Select(g => g.Key))
            .Concat(austritte.Select(g => g.Key))
            .Append(heute.Year)
            .Distinct()
            .OrderDescending()
            .Select(jahr =>
            {
                var zugesagt = saetze[jahr].Where(z => z.Status == ZusageStatus.ZUGESAGT).ToList();
                var gefehlt = zugesagt.Count(z => !anwesenheiten.Contains((z.TerminId, z.MitgliedId)));
                var einnahmen = durchgefuehrt[jahr]
                    .Where(t => Zaehlregeln.EinnahmeZaehlt(t.Status, t.Rechnung))
                    .Sum(t => t.PreisCent ?? 0);

                return new JahresUeberblickDto(
                    jahr, durchgefuehrt[jahr].Count(), einnahmen,
                    Zaehlregeln.Quote(zugesagt.Count, saetze[jahr].Count()),
                    Zaehlregeln.Quote(gefehlt, zugesagt.Count),
                    eintritte[jahr].Count(), austritte[jahr].Count());
            })
            .ToList();
    }

    /// <summary>Groups the dates that are not in the future by year.</summary>
    /// <param name="daten">The dates, possibly missing.</param>
    /// <param name="heute">Today in German local time.</param>
    /// <returns>The past dates by year.</returns>
    private static ILookup<int, DateTime> BisHeute(IEnumerable<DateTime?> daten, DateTime heute) =>
        daten.OfType<DateTime>().Where(d => d.Date <= heute.Date).ToLookup(d => d.Year);
}
