using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Statistik;

public sealed record EinzelprobeStatistikEingabe(EinzelprobeStatus Status, DateTime Datum, IReadOnlySet<int> AnwesendeMitgliedIds);
public sealed record ProbenreiheStatistikEingabe(int Id, string Wert, IReadOnlyList<EinzelprobeStatistikEingabe> Einzelproben);

public sealed record MitgliedProbenplanungEingabe(
    int MitgliedId, string Name, IReadOnlyList<int> ProbenreihenIds, bool IstAusbilder,
    bool Aktiv);

/// Gezaehlt wird nur, wer einer Probenreihe zugeordnet ist: in die Anwesenheitsquote nur
/// aktive Mitglieder (ohne Austrittsdatum), in die Ausbilderverguetung auch ausgetretene.
///
/// **Seit dem 2026-09-15 kann ein Mitglied in mehreren Reihen sein.** Die Anwesenheitsquote
/// bekommt deshalb JE REIHE eine Zeile - eine Quote ueber beide Reihen hinweg waere
/// irrefuehrend, weil Anfaenger- und Hauptprobe verschieden oft stattfinden. Die
/// Ausbilderverguetung dagegen zaehlt ueber alle Reihen ZUSAMMEN: Verguetet wird die
/// gehaltene Probe, gleich zu welcher Reihe sie gehoert.
public static class StatistikProbenplanung
{
    public static ProbenplanungStatistikDto Berechnen(
        IReadOnlyList<ProbenreiheStatistikEingabe> probenreihen, IReadOnlyList<MitgliedProbenplanungEingabe> mitglieder)
    {
        var jeProbenreihe = probenreihen.Select(pr =>
        {
            var stattfindend = pr.Einzelproben.Count(e => e.Status == EinzelprobeStatus.STATTFINDEND);
            var ausgefallen = pr.Einzelproben.Count(e => e.Status == EinzelprobeStatus.AUSGEFALLEN);
            var gesamt = stattfindend + ausgefallen;
            return new ProbenreiheStatistikEintrag(pr.Id, pr.Wert, stattfindend, ausgefallen, gesamt > 0 ? (double)ausgefallen / gesamt : null);
        }).ToList();

        var probenreiheById = probenreihen.ToDictionary(pr => pr.Id);
        var anwesenheitsquoteJeMitglied = new List<MitgliedProbenQuoteEintrag>();
        var ausbilderVerguetung = new List<AusbilderVerguetungEintrag>();

        foreach (var mitglied in mitglieder)
        {
            var reihen = mitglied.ProbenreihenIds
                .Select(id => probenreiheById.GetValueOrDefault(id))
                .Where(pr => pr is not null)
                .Select(pr => pr!)
                .ToList();
            if (reihen.Count == 0) continue;

            // Je Reihe eine eigene Quotenzeile, siehe Klassenkommentar.
            if (mitglied.Aktiv)
            {
                foreach (var probenreihe in reihen)
                {
                    var stattfindende = probenreihe.Einzelproben.Where(e => e.Status == EinzelprobeStatus.STATTFINDEND).ToList();
                    var da = stattfindende.Count(e => e.AnwesendeMitgliedIds.Contains(mitglied.MitgliedId));
                    anwesenheitsquoteJeMitglied.Add(new MitgliedProbenQuoteEintrag(
                        mitglied.MitgliedId, mitglied.Name, probenreihe.Id, probenreihe.Wert, stattfindende.Count, da,
                        stattfindende.Count > 0 ? (double)da / stattfindende.Count : null));
                }
            }

            if (mitglied.IstAusbilder)
            {
                var jeJahrMap = new Dictionary<int, int>();
                foreach (var einzelprobe in reihen.SelectMany(pr => pr.Einzelproben)
                             .Where(e => e.Status == EinzelprobeStatus.STATTFINDEND))
                {
                    if (!einzelprobe.AnwesendeMitgliedIds.Contains(mitglied.MitgliedId)) continue;
                    var jahr = einzelprobe.Datum.Year;
                    jeJahrMap[jahr] = jeJahrMap.GetValueOrDefault(jahr) + 1;
                }
                ausbilderVerguetung.Add(new AusbilderVerguetungEintrag(
                    mitglied.MitgliedId, mitglied.Name,
                    jeJahrMap.Select(kv => new JahresAnwesendEintrag(kv.Key, kv.Value)).OrderBy(e => e.Jahr).ToList()));
            }
        }

        return new ProbenplanungStatistikDto(jeProbenreihe, anwesenheitsquoteJeMitglied, ausbilderVerguetung);
    }
}
