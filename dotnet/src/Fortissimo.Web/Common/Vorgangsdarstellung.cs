using Fortissimo.Shared;

namespace Fortissimo.Web.Common;

/// Die deutschen Beschriftungen der beiden Kundenvorgaenge und der Zahlungsart an einer
/// Stelle: Sie erscheinen an drei Orten - als zuschaltbare Spalten der Terminliste und in
/// den beiden Abrechnungsabschnitten der Terminseite.
///
/// Neben `Zusagedarstellung` und nicht darin: Dort stehen ZusageStatus und TerminStatus.
/// Ein Klassenname, der zugleich ein `Fortissimo.Shared`-Namensraum ist, liefe beim
/// qualifizierten Zugriff in dieselbe Falle wie `Api` (CS0118) - "Vorgangsdarstellung"
/// ist keiner.
public static class Vorgangsdarstellung
{
    /// In der Reihenfolge der Klappliste.
    public static readonly IReadOnlyList<SpielauftragStatus> AlleSpielauftrag =
        [SpielauftragStatus.ERSTELLT, SpielauftragStatus.VERSENDET, SpielauftragStatus.UNTERSCHRIEBEN];

    public static readonly IReadOnlyList<RechnungStatus> AlleRechnung =
        [RechnungStatus.OFFEN, RechnungStatus.BEZAHLT, RechnungStatus.STORNIERT];

    public static readonly IReadOnlyList<Zahlungsart> AlleZahlungsarten =
        [Zahlungsart.BAR, Zahlungsart.UEBERWEISUNG];

    public static string Text(SpielauftragStatus status) => status switch
    {
        SpielauftragStatus.ERSTELLT => "Erstellt",
        SpielauftragStatus.VERSENDET => "Versendet",
        _ => "Unterschrieben",
    };

    public static string Text(RechnungStatus status) => status switch
    {
        RechnungStatus.OFFEN => "Offen",
        RechnungStatus.BEZAHLT => "Bezahlt",
        _ => "Storniert",
    };

    public static string Text(Zahlungsart art) => art == Zahlungsart.BAR ? "Bar" : "Überweisung";

    /// Fuer die drei nullbaren Stellen: kein Vorgang heisst Gedankenstrich, nicht "Offen".
    /// "nicht angelegt" und "angelegt, aber offen" sind zweierlei - dieselbe Unterscheidung,
    /// die `Anzeige.EuroOderStrich` zwischen "nicht erfasst" und "kostenlos" macht.
    public static string TextOderStrich(SpielauftragStatus? status) => status is { } s ? Text(s) : "–";

    public static string TextOderStrich(RechnungStatus? status) => status is { } s ? Text(s) : "–";

    public static string TextOderStrich(Zahlungsart? art) => art is { } a ? Text(a) : "–";
}
