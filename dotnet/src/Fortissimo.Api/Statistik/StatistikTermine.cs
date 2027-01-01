using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Statistik;

// Eingabeform, wie StatistikService sie laedt - Zwischenform fuer die Berechnung unten,
// kein Wire-DTO.
public sealed record InstrumentenzuordnungEingabe(int InstrumententypId, int Stimme);
public sealed record ZusageMitgliedEingabe(int MitgliedId, IReadOnlyList<InstrumentenzuordnungEingabe> Instrumentenzuordnungen);
public sealed record MindestbesetzungEingabe(int InstrumententypId, string InstrumententypWert, int Stimme, int Anzahl);

/// <summary>Represents an appointment as input of the appointment statistics.</summary>
/// <param name="Id">The appointment.</param>
/// <param name="Bezeichnung">The name of the appointment.</param>
/// <param name="Datum">The calendar day.</param>
/// <param name="OeffentlichSichtbar">Whether the appointment is public.</param>
/// <param name="PreisCent">The agreed price in cents.</param>
/// <param name="TerminartWert">The type of the appointment.</param>
/// <param name="Mindestbesetzung">The required positions.</param>
/// <param name="Zusagen">The accepted invitations.</param>
/// <param name="Status">The status of the appointment.</param>
/// <param name="Rechnung">The status of the invoice, if any.</param>
public sealed record TerminStatistikEingabe(
    int Id, string Bezeichnung, DateTime Datum, bool OeffentlichSichtbar, int? PreisCent, string TerminartWert,
    IReadOnlyList<MindestbesetzungEingabe> Mindestbesetzung, IReadOnlyList<ZusageMitgliedEingabe> Zusagen,
    TerminStatus Status, RechnungStatus? Rechnung);

public sealed record KundeStatistikEingabe(KundeStatus Status, DateTime CreatedAt);

/// <summary>Reine Berechnung, keine DB-Zugriffe.</summary>
public static class StatistikTermine
{
    /// <summary>
    /// Verteilt die zugesagten Mitglieder auf die Positions-Slots der Mindestbesetzung, wobei
    /// jedes Mitglied hoechstens eine Position belegt (maximales bipartites Matching,
    /// Algorithmus von Kuhn). Liefert je Zeile die Anzahl belegter Slots.
    ///
    /// Noetig, weil ein Mitglied ueber mehrere Vortragsarten mehrere Instrumentenzuordnungen
    /// haben kann und sonst in mehreren Zeilen zugleich als besetzt gaelte, obwohl es real
    /// nur eine Position spielen kann.
    /// </summary>
    private static int[] VerteileZusagenAufPositionen(IReadOnlyList<MindestbesetzungEingabe> zeilen, IReadOnlyList<ZusageMitgliedEingabe> zusagen)
    {
        var slotZuZeile = new List<int>();
        for (var zeilenIndex = 0; zeilenIndex < zeilen.Count; zeilenIndex++)
            for (var i = 0; i < zeilen[zeilenIndex].Anzahl; i++)
                slotZuZeile.Add(zeilenIndex);

        var kandidatenJeSlot = slotZuZeile.Select(zeilenIndex =>
        {
            var zeile = zeilen[zeilenIndex];
            var kandidaten = new List<int>();
            for (var zusageIndex = 0; zusageIndex < zusagen.Count; zusageIndex++)
            {
                var passt = zusagen[zusageIndex].Instrumentenzuordnungen.Any(
                    zuordnung => zuordnung.InstrumententypId == zeile.InstrumententypId && zuordnung.Stimme == zeile.Stimme);
                if (passt) kandidaten.Add(zusageIndex);
            }
            return kandidaten;
        }).ToList();

        var slotJeMitglied = new Dictionary<int, int>();

        bool VersucheZuBelegen(int slot, HashSet<int> besuchteMitglieder)
        {
            foreach (var mitgliedIndex in kandidatenJeSlot[slot])
            {
                if (!besuchteMitglieder.Add(mitgliedIndex)) continue;
                if (!slotJeMitglied.TryGetValue(mitgliedIndex, out var bisherigerSlot) || VersucheZuBelegen(bisherigerSlot, besuchteMitglieder))
                {
                    slotJeMitglied[mitgliedIndex] = slot;
                    return true;
                }
            }
            return false;
        }

        for (var slot = 0; slot < slotZuZeile.Count; slot++)
            VersucheZuBelegen(slot, []);

        var belegtJeZeile = new int[zeilen.Count];
        foreach (var slot in slotJeMitglied.Values)
            belegtJeZeile[slotZuZeile[slot]] += 1;
        return belegtJeZeile;
    }

    public static TerminStatistikDto Berechnen(IReadOnlyList<TerminStatistikEingabe> termine, IReadOnlyList<KundeStatistikEingabe> kunden)
    {
        var anzahlNachTerminartMap = new Dictionary<string, int>();
        var oeffentlich = 0;
        var intern = 0;
        var terminEntwicklungMap = new Dictionary<int, int>();
        var einnahmenGesamtCent = 0;
        var einnahmenJeTerminartMap = new Dictionary<string, int>();
        var besetzungsgrad = new List<BesetzungsgradEintrag>();

        // Nur Geschehenes zaehlt: kuenftige, angefragte und stornierte Termine bleiben aussen vor.
        foreach (var termin in termine.Where(t => t.Status.IstDurchgefuehrt()))
        {
            var terminartLabel = termin.TerminartWert;
            anzahlNachTerminartMap[terminartLabel] = anzahlNachTerminartMap.GetValueOrDefault(terminartLabel) + 1;

            if (termin.OeffentlichSichtbar) oeffentlich += 1; else intern += 1;

            var jahr = termin.Datum.Year;
            terminEntwicklungMap[jahr] = terminEntwicklungMap.GetValueOrDefault(jahr) + 1;

            if (termin.PreisCent is not null && Zaehlregeln.EinnahmeZaehlt(termin.Status, termin.Rechnung))
            {
                einnahmenGesamtCent += termin.PreisCent.Value;
                einnahmenJeTerminartMap[terminartLabel] = einnahmenJeTerminartMap.GetValueOrDefault(terminartLabel) + termin.PreisCent.Value;
            }

            if (termin.Mindestbesetzung.Count > 0)
            {
                var belegtJeZeile = VerteileZusagenAufPositionen(termin.Mindestbesetzung, termin.Zusagen);
                var zeilen = termin.Mindestbesetzung.Select((zeile, zeilenIndex) =>
                {
                    var zugesagt = termin.Zusagen.Count(zusage => zusage.Instrumentenzuordnungen.Any(
                        zuordnung => zuordnung.InstrumententypId == zeile.InstrumententypId && zuordnung.Stimme == zeile.Stimme));
                    return new BesetzungsgradZeile(
                        zeile.InstrumententypId, zeile.InstrumententypWert, zeile.Stimme, zeile.Anzahl, zugesagt,
                        belegtJeZeile[zeilenIndex] >= zeile.Anzahl);
                }).ToList();
                besetzungsgrad.Add(new BesetzungsgradEintrag(termin.Id, termin.Bezeichnung, termin.Datum, zeilen, zeilen.All(z => z.Erfuellt)));
            }
        }

        var erstanfrage = kunden.Count(k => k.Status == KundeStatus.ERSTANFRAGE);
        var kunde = kunden.Count(k => k.Status == KundeStatus.KUNDE);
        var neuanfragenJeJahrMap = new Dictionary<int, int>();
        foreach (var k in kunden)
        {
            var jahr = k.CreatedAt.Year;
            neuanfragenJeJahrMap[jahr] = neuanfragenJeJahrMap.GetValueOrDefault(jahr) + 1;
        }

        return new TerminStatistikDto(
            anzahlNachTerminartMap.Select(kv => new VerteilungsEintrag(kv.Key, kv.Value)).ToList(),
            new OeffentlichVsInternDto(oeffentlich, intern),
            terminEntwicklungMap.Select(kv => new JahresAnzahlEintrag(kv.Key, kv.Value)).OrderBy(e => e.Jahr).ToList(),
            einnahmenGesamtCent,
            einnahmenJeTerminartMap.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new TerminartUmsatzEintrag(kv.Key, kv.Value)).ToList(),
            besetzungsgrad,
            new KundenentwicklungDto(
                new KundenStatusVerteilungDto(erstanfrage, kunde),
                neuanfragenJeJahrMap.Select(kv => new JahresAnzahlEintrag(kv.Key, kv.Value)).OrderBy(e => e.Jahr).ToList()));
    }
}
