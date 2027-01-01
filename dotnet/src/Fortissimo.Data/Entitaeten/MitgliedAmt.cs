namespace Fortissimo.Data.Entitaeten;

/// Ein Amt, das ein Mitglied bekleidet - Abteilungsleiter, Kassenwart, Jugendwart,
/// Registerfuehrer Floeten und so fort. Eine eigene Zuordnungstabelle, weil beide Seiten
/// mehrfach vorkommen: Wer Kassenwart ist, kann zugleich Registerfuehrer sein, und ein
/// Registerfuehrer-Amt kann auf mehrere Schultern verteilt sein (Entscheidung des Nutzers
/// vom 2026-09-15).
///
/// Die Aemter selbst sind Stammdaten (Kategorie "aemter"), keine eigene Tabelle: Sie werden
/// angelegt, umbenannt, sortiert und stillgelegt wie Register oder Vortragsarten - genau
/// das, was die Stammdatenverwaltung schon kann.
public partial class MitgliedAmt
{
    public int Id { get; set; }

    public int MitgliedId { get; set; }

    public int AmtId { get; set; }

    public virtual Mitglied Mitglied { get; set; } = null!;

    public virtual StammdatenWert Amt { get; set; } = null!;
}
