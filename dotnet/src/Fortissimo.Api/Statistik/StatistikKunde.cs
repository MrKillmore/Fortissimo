using System.Globalization;
using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Statistik;

/// <summary>Represents an appointment of one customer as input of the customer statistics.</summary>
/// <remarks>The list must be sorted by date, ascending: <see cref="StatistikKunde.Berechnen"/> reads the first and last entry.</remarks>
/// <param name="Datum">The calendar day.</param>
/// <param name="Status">The status of the appointment.</param>
/// <param name="PreisCent">The agreed price in cents.</param>
/// <param name="TerminartWert">The type of the appointment.</param>
/// <param name="Rechnung">The status of the invoice, if any.</param>
public sealed record TerminKundeStatistikEingabe(DateTime Datum, TerminStatus Status, int? PreisCent, string TerminartWert, RechnungStatus? Rechnung);

/// <summary>
/// Auftrittsbilanz eines Kunden: Anzahl und Umsatz der Termine, aufgeschluesselt nach Jahr
/// und Terminart. Der Umsatz folgt <see cref="Zaehlregeln.EinnahmeZaehlt"/>.
/// </summary>
public static class StatistikKunde
{
    public static KundeAuftrittsStatistikDto Berechnen(IReadOnlyList<TerminKundeStatistikEingabe> termine)
    {
        var durchgefuehrt = 0;
        var storniert = 0;
        var umsatzGesamtCent = 0;

        var jeJahr = new Dictionary<int, (int Anzahl, int UmsatzCent)>();
        var jeTerminart = new Dictionary<string, int>();

        foreach (var termin in termine)
        {
            var jahr = termin.Datum.Year;
            var jahrEintrag = jeJahr.GetValueOrDefault(jahr);
            jahrEintrag.Anzahl += 1;

            jeTerminart[termin.TerminartWert] = jeTerminart.GetValueOrDefault(termin.TerminartWert) + 1;

            if (termin.Status == TerminStatus.STORNIERT)
            {
                storniert += 1;
            }
            else if (termin.Status.IstDurchgefuehrt())
            {
                durchgefuehrt += 1;
                if (Zaehlregeln.EinnahmeZaehlt(termin.Status, termin.Rechnung))
                {
                    umsatzGesamtCent += termin.PreisCent ?? 0;
                    jahrEintrag.UmsatzCent += termin.PreisCent ?? 0;
                }
            }

            jeJahr[jahr] = jahrEintrag;
        }

        return new KundeAuftrittsStatistikDto(
            termine.Count, durchgefuehrt, storniert, umsatzGesamtCent,
            termine.Count > 0 ? ZuIsoString(termine[0].Datum) : null,
            termine.Count > 0 ? ZuIsoString(termine[^1].Datum) : null,
            jeJahr.OrderBy(kv => kv.Key).Select(kv => new JahresAuftragEintrag(kv.Key, kv.Value.Anzahl, kv.Value.UmsatzCent)).ToList(),
            jeTerminart.OrderByDescending(kv => kv.Value).Select(kv => new VerteilungsEintrag(kv.Key, kv.Value)).ToList());
    }

    /// <c>datum</c> steht als UTC-Mitternacht in der DB (ZeitstempelKonvention). Das
    /// Wire-Format verlangt dreistellige Millisekunden und "Z" statt Offset.
    private static string ZuIsoString(DateTime datum) =>
        DateTime.SpecifyKind(datum, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
}
