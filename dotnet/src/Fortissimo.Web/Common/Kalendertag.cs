namespace Fortissimo.Web.Common;

/// Ein Kalendertag steht als UTC-Mitternacht in der Datenbank (ZeitstempelKonvention);
/// `MudDatePicker` liefert dagegen einen lokalen `DateTime`. Ohne diese Umrechnung wandert
/// ein Geburtstag oder ein Termindatum beim Speichern um einen Tag - und zwar nur fuer
/// Benutzer oestlich oder westlich von UTC, also unter Berlin unauffaellig.
///
/// Gegenstueck zu `Anzeige.Tagesdatum`, das den Rueckweg geht (und ein Kalenderdatum
/// ausdruecklich NICHT nach Berlin umrechnet).
public static class Kalendertag
{
    public static DateTime? AusEingabe(DateTime? datum) =>
        datum is null ? null : DateTime.SpecifyKind(datum.Value.Date, DateTimeKind.Utc);
}
