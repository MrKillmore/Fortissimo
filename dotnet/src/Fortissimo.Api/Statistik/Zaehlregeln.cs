using System.Globalization;
using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;

namespace Fortissimo.Api.Statistik;

/// <summary>Provides the counting and ordering rules shared by the statistics.</summary>
public static class Zaehlregeln
{
    /// <summary>Compares member names the way German readers expect, umlauts next to their base letter.</summary>
    private static readonly StringComparer Namensvergleich = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), ignoreCase: true);

    /// <summary>
    /// Determines whether the price of an appointment counts as income: it took place and either has an invoice
    /// that is not cancelled, or it is closed and has no invoice at all.
    /// </summary>
    /// <param name="status">The status of the appointment.</param>
    /// <param name="rechnung">The status of its invoice, or <see langword="null"/> without an invoice.</param>
    /// <returns><see langword="true"/> if the price counts; otherwise, <see langword="false"/>.</returns>
    public static bool EinnahmeZaehlt(TerminStatus status, RechnungStatus? rechnung) =>
        status.IstDurchgefuehrt()
        && (rechnung is null ? status == TerminStatus.ABGESCHLOSSEN : rechnung != RechnungStatus.STORNIERT);

    /// <summary>Creates a quota; without anything to count it has no value.</summary>
    /// <param name="zaehler">The number of hits.</param>
    /// <param name="nenner">The number of cases.</param>
    /// <returns>The quota.</returns>
    public static QuoteEintrag Quote(int zaehler, int nenner) =>
        new(zaehler, nenner, nenner > 0 ? (double)zaehler / nenner : null);

    /// <summary>Orders member quotas by quota and number of appointments, both descending, then by name.</summary>
    /// <param name="eintraege">The entries to order.</param>
    /// <returns>The ordered entries.</returns>
    public static IOrderedEnumerable<MitgliedQuoteEintrag> NachQuote(IEnumerable<MitgliedQuoteEintrag> eintraege) =>
        eintraege.OrderByDescending(e => e.Quote).ThenByDescending(e => e.Nenner).ThenBy(e => e.Name, Namensvergleich);
}
